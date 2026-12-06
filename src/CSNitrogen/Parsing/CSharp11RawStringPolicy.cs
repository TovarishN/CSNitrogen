using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp11RawStringPolicy
{
    internal static ParseIssue UnsupportedAliasFormat(TextSpan span) =>
        new("CSN2087", "A depth-zero colon in a raw interpolation begins its format. This alias-shaped format is unsupported.",
            span, IssueCategory.UnsupportedCoverage);

    internal static void Check(SyntaxTree tree, Version version, List<ParseIssue> issues)
    {
        if (version.Major < 11)
            return;

        for (int node = 0; node < tree.NodeCount; node++)
        {
            if (RawPlain_MultiLineNode.Is(tree, node))
            {
                var layout = RawPlain_MultiLineNode.Create(tree, node);
                CheckLayout(tree, layout.Header.Index, layout.ClosingLine.Index, [], issues);
            }
            else if (RawInterpolatedStringExpression_MultiLineNode.Is(tree, node))
            {
                var layout = RawInterpolatedStringExpression_MultiLineNode.Create(tree, node);
                var holes = new List<TextSpan>();
                foreach (var part in layout.Parts)
                    if (RawInterpolatedStringExpression_HoleNode.Is(tree, part.Index))
                        holes.Add(tree.Span(part.Index));
                CheckLayout(tree, layout.Header.Index, layout.ClosingLine.Index, holes, issues);
            }
        }
    }

    private static void CheckLayout(SyntaxTree tree, int header, int closingLine, IReadOnlyList<TextSpan> holes,
        List<ParseIssue> issues)
    {
        if (header == SyntaxTree.NoNode || closingLine == SyntaxTree.NoNode)
            return;

        var close = tree.Span(closingLine);
        var source = tree.Text.AsSpan();
        int newlineWidth = SourceNewlineWidth(source, close.Start);
        if (close.Length <= newlineWidth)
            return;

        var indent = source.Slice(close.Start + newlineWidth, close.Length - newlineWidth);
        int start = tree.Span(header).End;
        int cursor = start;
        int nextHole = 0;
        bool containsHole = false;
        while (cursor < close.Start)
        {
            if (nextHole < holes.Count && cursor == holes[nextHole].Start)
            {
                containsHole = true;
                cursor = holes[nextHole++].End;
                continue;
            }

            if (CSharpTrivia.IsNewline(source[cursor]))
            {
                if (!CheckLine(source[start..cursor], start, indent, containsHole, issues))
                    return;
                cursor += SourceNewlineWidth(source, cursor);
                start = cursor;
                containsHole = false;
            }
            else
                cursor++;
        }

        CheckLine(source[start..close.Start], start, indent, containsHole, issues);
    }

    private static bool CheckLine(ReadOnlySpan<char> line, int start, ReadOnlySpan<char> indent, bool containsHole,
        List<ParseIssue> issues)
    {
        int leading = 0;
        while (leading < line.Length && char.IsWhiteSpace(line[leading]))
            leading++;
        bool blank = !containsHole && leading == line.Length;
        var whitespace = line[..leading];
        if (whitespace.StartsWith(indent) || blank && indent.StartsWith(whitespace))
            return true;

        int mismatch = 0;
        while (mismatch < whitespace.Length && mismatch < indent.Length && whitespace[mismatch] == indent[mismatch])
            mismatch++;
        issues.Add(new("CSN2086", "Raw string content must match the indentation of the closing delimiter.",
            new(start + mismatch, mismatch < line.Length ? 1 : 0), IssueCategory.Syntax));
        return false;
    }

    private static int SourceNewlineWidth(ReadOnlySpan<char> source, int index) =>
        source[index] == '\r' && index + 1 < source.Length && source[index + 1] == '\n' ? 2 : 1;
}
