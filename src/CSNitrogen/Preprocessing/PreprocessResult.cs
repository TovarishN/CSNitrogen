using System.Numerics;
using Nitrogen;
using CSNitrogen.Parsing;
namespace CSNitrogen.Preprocessing;
public sealed record DirectiveRecord(string Kind, string Argument, TextSpan Span, int ArgumentStart, int Line, bool Active);
public sealed record LineMapping(int PhysicalLine, int? LogicalLine, string? File, bool Hidden);
public sealed record MappedLocation(int PhysicalLine, int Character, int LogicalLine, string? File, bool Hidden)
{
    /// <summary>Zero-based logical UTF-16 column. Character is the physical column.</summary>
    public long LogicalCharacter { get; init; } = Character;
}
/// <summary>Exact zero-based logical coordinate. A historical #line 0 maps to -1.</summary>
public sealed record ExactMappedLocation(int PhysicalLine, int Character, BigInteger LogicalLine, string? File, bool Hidden)
{
    /// <summary>One-based line number; zero is permitted by the historical directive grammar.</summary>
    public BigInteger LineNumber => LogicalLine + BigInteger.One;
    /// <summary>Zero-based logical UTF-16 column. Character is the physical column.</summary>
    public long LogicalCharacter { get; init; } = Character;
}
/// <summary>Zero-based authored line span with an exclusive end and an unmapped UTF-16 column offset.</summary>
public sealed record EnhancedLineSpan(int StartLine, int StartCharacter, int EndLine, int EndCharacter, int CharacterOffset);
/// <summary>A zero-based logical position in UTF-16 coordinates.</summary>
public readonly record struct MappedLinePosition(BigInteger Line, long Character);
/// <summary>Mapped positions with an exclusive end, resolved under the directive applying to the start.</summary>
public sealed record ExactMappedSpan(MappedLinePosition Start, MappedLinePosition End, string? File, bool Hidden);
/// <summary>Exact mapping beginning at PhysicalLine; null LogicalLine restores physical coordinates.
/// NumberSpelling retains authored decimal digits (including leading zeros); DirectiveSpan uses original UTF-16 offsets.</summary>
public sealed record ExactLineMapping(int PhysicalLine, BigInteger? LogicalLine, string? File, bool Hidden,
    string? NumberSpelling, TextSpan DirectiveSpan)
{
    /// <summary>The authored logical extent for an enhanced #line directive.</summary>
    public EnhancedLineSpan? MappedSpan { get; init; }
}
public sealed class PreprocessResult
{
    internal PreprocessResult(string source,string masked,IEnumerable<DirectiveRecord> directives,IEnumerable<TextSpan> inactive,
        IEnumerable<ParseIssue> issues,IEnumerable<ExactLineMapping> mappings,Version version)
    { _version=version;OriginalText=source;MaskedText=masked;Directives=Array.AsReadOnly(directives.ToArray());InactiveSpans=Array.AsReadOnly(inactive.ToArray());
      Issues=Array.AsReadOnly(issues.ToArray());ExactLineMappings=Array.AsReadOnly(mappings.ToArray()); }
    private readonly Version _version;
    /// <summary>The language version this text was preprocessed for.</summary>
    public Version Version=>_version;
    /// <summary>Line starts where the scan carried a block comment or verbatim string in (for incremental reprocessing).</summary>
    internal OpenLine[] OpenLines {get;init;}=[];
    /// <summary>The conditional symbols supplied for this text.</summary>
    internal string[] Symbols {get;init;}=[];
    internal bool FileBasedProgram { get; init; }
    public string OriginalText {get;}
    public string MaskedText {get;}
    public IReadOnlyList<DirectiveRecord> Directives {get;}
    public IReadOnlyList<TextSpan> InactiveSpans {get;}
    public IReadOnlyList<ParseIssue> Issues {get;}
    public IReadOnlyList<ExactLineMapping> ExactLineMappings {get;}
    /// <summary>Compatibility projection. Throws OverflowException if any logical line is outside Int32.</summary>
    public IReadOnlyList<LineMapping> LineMappings => Array.AsReadOnly(ExactLineMappings.Select(m=>
        new LineMapping(m.PhysicalLine,m.LogicalLine is { } n?checked((int)n):null,m.File,m.Hidden)).ToArray());
    public bool HasErrors=>Issues.Any(i=>i.Severity==DiagnosticSeverity.Error);
    /// <summary>Compatibility query with checked conversion of the exact zero-based logical line.</summary>
    public MappedLocation MapLocation(int offset)
    {
        var exact=MapLocationExact(offset);
        return new(exact.PhysicalLine,exact.Character,checked((int)exact.LogicalLine),exact.File,exact.Hidden)
            { LogicalCharacter = exact.LogicalCharacter };
    }
    /// <summary>Returns false only for a logical-line overflow. Invalid offsets still throw.</summary>
    public bool TryMapLocation(int offset,out MappedLocation? location)
    {
        var exact=MapLocationExact(offset);
        if(exact.LogicalLine<int.MinValue || exact.LogicalLine>int.MaxValue){location=null;return false;}
        location=new(exact.PhysicalLine,exact.Character,(int)exact.LogicalLine,exact.File,exact.Hidden)
            { LogicalCharacter = exact.LogicalCharacter };
        return true;
    }
    public ExactMappedLocation MapLocationExact(int offset)
    {
        if(offset<0 || offset>OriginalText.Length)throw new ArgumentOutOfRangeException(nameof(offset));
        var line = FindLine(offset);
        var mapping = FindMapping(line);
        var position = MapPosition(line, offset, mapping);
        return new(line.Number, offset - line.Start, position.Line, mapping?.File, mapping?.Hidden ?? false)
            { LogicalCharacter = position.Character };
    }

    /// <summary>Maps a UTF-16 source range. A range starting before the offset on the first enhanced line
    /// maps to the whole authored extent. The directive applying to the start also maps the end.</summary>
    public ExactMappedSpan MapSpanExact(TextSpan span)
    {
        if (span.Start < 0 || span.Start > OriginalText.Length || span.Length < 0
            || span.Length > OriginalText.Length - span.Start)
            throw new ArgumentOutOfRangeException(nameof(span));

        var start = FindLine(span.Start);
        var mapping = FindMapping(start);
        if (mapping?.MappedSpan is { } enhanced && start.Number == mapping.PhysicalLine
            && span.Start - start.Start < enhanced.CharacterOffset)
        {
            return new(new(enhanced.StartLine, enhanced.StartCharacter),
                new(enhanced.EndLine, enhanced.EndCharacter), mapping.File, mapping.Hidden);
        }

        int end = span.Start + span.Length;
        var endLine = end < start.After ? start : FindLine(end);
        return new(MapPosition(start, span.Start, mapping), MapPosition(endLine, end, mapping),
            mapping?.File, mapping?.Hidden ?? false);
    }

    private SourceLine FindLine(int offset) =>
        SourceLines.Enumerate(OriginalText, _version).TakeWhile(line => line.Start <= offset).Last();

    private ExactLineMapping? FindMapping(SourceLine line) =>
        ExactLineMappings.LastOrDefault(mapping => mapping.PhysicalLine <= line.Number);

    private static MappedLinePosition MapPosition(SourceLine line, int offset, ExactLineMapping? mapping)
    {
        BigInteger logicalLine = mapping?.LogicalLine is { } number
            ? number + line.Number - mapping.PhysicalLine
            : line.Number;
        long character = offset - line.Start;
        if (mapping?.MappedSpan is { } span && line.Number == mapping.PhysicalLine)
            character = span.StartCharacter + Math.Max(0, character - span.CharacterOffset);
        return new(logicalLine, character);
    }
}
internal sealed record SourceLine(int Start,int End,int After,int Number);
/// <summary>A line start at which the directive scan carried state <c>State</c> (opened at <c>Opened</c>) in.</summary>
internal readonly record struct OpenLine(int Start,int State,int Opened);
internal static class SourceLines
{
    internal static IEnumerable<SourceLine> Enumerate(string text,Version? version=null)
    {
        int position=0,number=0;
        do
        {
            int start=position;while(position<text.Length&&!CSharpTrivia.IsNewline(text[position],version?.Major==1))position++;
            int end=position;
            if(position<text.Length){if(text[position++]=='\r'&&position<text.Length&&text[position]=='\n')position++;}
            yield return new(start,end,position,number++);
            if(position==end)break;
        }while(position<=text.Length);
    }
}
