using System.Globalization;
using System.Numerics;
using CSNitrogen.Parsing;
using Nitrogen;
namespace CSNitrogen.Preprocessing;
internal sealed class DirectiveEffects(Version version,List<ParseIssue> issues,string source)
{
    private readonly Stack<(int Depth,int Start)> _regions=[];
    internal List<ExactLineMapping> Mappings {get;}=[];
    private void Error(string code,string message,DirectiveRecord d,IssueCategory category=IssueCategory.Preprocessing)=>issues.Add(new(code,message,d.Span,category));
    internal void ConditionalBoundary(DirectiveRecord d,int depth)
    {
        if(_regions.TryPeek(out var region)&&region.Depth>=depth)Error("CSN1201","A region cannot cross conditional sections.",d);
    }
    internal void Apply(DirectiveRecord d,int depth,int lineStart)
    {
        string argument=DirectiveArguments.WithoutComment(d.Argument,version);
        switch(d.Kind)
        {
            case "region":_regions.Push((depth,d.Span.Start));break;
            case "endregion":
                if(!_regions.TryPeek(out var top)||top.Depth!=depth)Error("CSN1201","Unmatched or overlapping #endregion.",d);
                else _regions.Pop();break;
            case "error":case "warning":
                if(d.Active)issues.Add(new(d.Kind=="error"?"CSN1202":"CSN1203",d.Argument.Trim(),d.Span,IssueCategory.Preprocessing,
                    d.Kind=="error"?DiagnosticSeverity.Error:DiagnosticSeverity.Warning));break;
            case "line":
                if (d.Active || version.Major <= 6)
                    ApplyLocationDirective(d, argument, lineStart);
                break;
            case "nullable":
                if (version.Major < 8)
                {
                    if (d.Active || version.Major <= 6) Later(d, 8);
                }
                else if (d.Active) CheckNullable(d, argument);
                break;
            case "pragma":
                if(version<new Version(2,0)){if(d.Active||version.Major<=6)Later(d,2);}
                else if(d.Active)issues.Add(new("CSN1203","Pragma payload preserved as implementation-defined compiler information; compiler effects are not applied.",d.Span,IssueCategory.Preprocessing,DiagnosticSeverity.Warning));
                break;
            case "" when version.Major < 14 && d.Argument.StartsWith(':'):if(d.Active||version.Major<=6)Later(d,14);break;
            default:Error("CSN1204","Unknown preprocessing directive.",d);break;
        }
    }
    private void Later(DirectiveRecord d,int minimum)
    {
        if(version<new Version(minimum,0))Error("CSN1205",$"Directive requires C# {minimum}.",d,IssueCategory.UnavailableFeature);
        else Error("CSN1206","This later-version directive is not implemented.",d,IssueCategory.UnsupportedCoverage);
    }
    private void CheckNullable(DirectiveRecord directive, string argument)
    {
        int end = 0;
        while (end < argument.Length && !UnicodePolicy.IsWhiteSpace(argument[end], version)) end++;
        string action = argument[..end];
        string target = UnicodePolicy.Trim(argument[end..], version);
        if (action is not ("enable" or "disable" or "restore") || target is not ("" or "annotations" or "warnings"))
            Error("CSN1209", "Expected enable, disable or restore, optionally followed by annotations or warnings.", directive);
    }

    private const int MaxLineNumber = 0xfeefed;

    private void ApplyLocationDirective(DirectiveRecord directive, string argument, int lineStart)
    {
        bool enhanced = argument.StartsWith('(');
        bool followsEnhanced = Mappings.LastOrDefault()?.MappedSpan is not null;
        if (version.Major >= 10 && (enhanced || followsEnhanced))
        {
            // The scanner already reported placement errors. A misplaced directive never changes the map.
            foreach (char character in source.AsSpan(lineStart, directive.Span.Start - lineStart))
                if (!DirectiveArguments.IsModernWhiteSpace(character)) return;

            int length = argument.Length;
            while (length > 0 && DirectiveArguments.IsModernWhiteSpace(argument[length - 1])) length--;
            argument = argument[..length];
        }

        if (enhanced)
        {
            if (version.Major < 10) Later(directive, 10);
            else ApplyLineSpan(directive, argument);
            return;
        }

        int count = Mappings.Count;
        ApplyLine(directive, argument, followsEnhanced);
        if (followsEnhanced && count == Mappings.Count)
            RecoverOrdinaryLine(directive, argument);
    }

    private void ApplyLine(DirectiveRecord d,string argument,bool followsEnhanced)
    {
        bool fourth=version==new Version(2,0);
        bool exactStandard=version.Major is 1 or 2 or 3 or 4 or 5 or 6;
        if(fourth && UnicodePolicy.TryNormalize(argument,version,true,out var indicator))
        {
            if(indicator is "default" or "hidden")argument=indicator;
            else
            {
                if(d.Active)issues.Add(new("CSN1203","Unrecognized implementation-defined line indicator; prior mapping retained.",d.Span,IssueCategory.Preprocessing,DiagnosticSeverity.Warning));
                return;
            }
        }
        int physical=d.Line+1;
        var previous=Mappings.LastOrDefault();
        if (followsEnhanced) previous = null;
        if(argument=="default")
        { if(d.Active)Mappings.Add(new(physical,null,null,false,null,d.Span));return; }
        if(argument=="hidden")
        {
            if(UnicodePolicy.IsHistorical(version)){Error("CSN1207","The pinned C# 1 line-indicator has no hidden alternative.",d);return;}
            if(d.Active)Mappings.Add(new(physical,previous?.LogicalLine is { } logical?logical+physical-previous.PhysicalLine:null,previous?.File,true,null,d.Span));return;
        }
        int end=0;while(end<argument.Length&&char.IsAsciiDigit(argument[end]))end++;
        if(end==0||!BigInteger.TryParse(argument.AsSpan(0,end),NumberStyles.None,CultureInfo.InvariantCulture,out var number)||(!exactStandard&&(number<1||number>int.MaxValue)))
        {Error("CSN1207","Expected decimal #line digits (positive Int32 for current profiles).",d);return;}
        bool ignored=!exactStandard&&number>MaxLineNumber;
        if(ignored)issues.Add(new("CSN1208","Line number exceeds the PDB representable limit; this mapping is ignored.",d.Span,IssueCategory.Preprocessing,DiagnosticSeverity.Warning));
        string? file=previous?.File;
        if(end<argument.Length)
        {
            int fileStart = end;
            while (fileStart < argument.Length && (followsEnhanced
                ? DirectiveArguments.IsModernWhiteSpace(argument[fileStart])
                : UnicodePolicy.IsWhiteSpace(argument[fileStart], version))) fileStart++;
            if(fileStart==end){Error("CSN1207","Whitespace is required before the mapped file name.",d);return;}
            string rest=argument[fileStart..];
            if(rest.Length<(exactStandard?3:2)||rest[0]!='"'||rest[^1]!='"'||rest[1..^1].Contains('"'))
            {Error("CSN1207","Expected a quoted mapped file name.",d);return;}
            file=rest[1..^1];
        }
        if(d.Active&&!ignored)Mappings.Add(new(physical,number-1,file,false,argument[..end],d.Span));
    }
    // After an enhanced mapping ends, a malformed ordinary directive can still have a valid prefix.
    private void RecoverOrdinaryLine(DirectiveRecord directive, string argument)
    {
        int physical = directive.Line + 1;
        int end = 0;
        while (end < argument.Length && char.IsAsciiDigit(argument[end])) end++;
        string spelling = argument[..end];
        if (int.TryParse(spelling, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            && number is >= 1 and <= MaxLineNumber)
        {
            string? file = null;
            int quote = end;
            while (quote < argument.Length && DirectiveArguments.IsModernWhiteSpace(argument[quote])) quote++;
            if (quote > end && quote < argument.Length && argument[quote] == '"')
            {
                int closing = argument.IndexOf('"', quote + 1);
                file = argument[(quote + 1)..(closing < 0 ? argument.Length : closing)];
            }

            Mappings.Add(new(physical, number - 1, file, false, spelling, directive.Span));
            return;
        }

        const string hidden = "hidden";
        bool isHidden = argument.StartsWith(hidden, StringComparison.Ordinal)
            && (argument.Length == hidden.Length || !UnicodePolicy.IsPart(argument[hidden.Length], version));
        Mappings.Add(new(physical, null, null, isHidden, null, directive.Span));
    }

    private void ApplyLineSpan(DirectiveRecord directive, string argument)
    {
        const int maxCharacter = 0x10000;
        int position = 0;
        int physical = directive.Line + 1;
        int offset = 0;
        if (DirectiveArguments.IsModernWhiteSpace(source[directive.ArgumentStart - 1])
            && ReadPosition(out int startLine, out int startCharacter)
            && Read('-')
            && ReadPosition(out int endLine, out int endCharacter)
            && (endLine > startLine || endLine == startLine && endCharacter >= startCharacter)
            && SkipWhitespace()
            && (!char.IsAsciiDigit(argument[position]) || ReadNumber(maxCharacter, out offset) && SkipWhitespace())
            && position < argument.Length - 1 && argument[position] == '"' && argument[^1] == '"'
            && argument.AsSpan(position + 1, argument.Length - position - 2).IndexOf('"') < 0)
        {
            string file = argument[(position + 1)..^1];
            // The authored end character is inclusive and numerically equal to the zero-based exclusive end.
            var span = new EnhancedLineSpan(startLine - 1, startCharacter - 1, endLine - 1, endCharacter, offset);
            Mappings.Add(new(physical, span.StartLine, file, false, null, directive.Span) { MappedSpan = span });
            return;
        }

        Error("CSN1207", "Expected an ordered #line span with valid decimal coordinates, an optional positive offset, and a quoted file name.", directive);
        Mappings.Add(new(physical, null, null, false, null, directive.Span));

        bool SkipWhitespace()
        {
            int start = position;
            while (position < argument.Length && DirectiveArguments.IsModernWhiteSpace(argument[position]))
                position++;
            return position > start && position < argument.Length;
        }

        bool Read(char token)
        {
            SkipWhitespace();
            if (position == argument.Length || argument[position] != token) return false;
            position++;
            return true;
        }

        bool ReadNumber(int max, out int value)
        {
            SkipWhitespace();
            int start = position;
            while (position < argument.Length && char.IsAsciiDigit(argument[position])) position++;
            return int.TryParse(argument.AsSpan(start, position - start), NumberStyles.None,
                CultureInfo.InvariantCulture, out value) && value >= 1 && value <= max;
        }

        bool ReadPosition(out int line, out int character)
        {
            line = character = 0;
            return Read('(') && ReadNumber(MaxLineNumber, out line) && Read(',')
                && ReadNumber(maxCharacter, out character) && Read(')');
        }
    }

    internal void Finish()
    {
        foreach(var region in _regions)issues.Add(new("CSN1201","Expected #endregion.",new(region.Start,0),IssueCategory.Preprocessing));
    }
}
