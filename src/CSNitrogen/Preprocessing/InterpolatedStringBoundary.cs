using CSNitrogen.Parsing;

namespace CSNitrogen.Preprocessing;

/// <summary>Finds the end of a regular or verbatim interpolation for directive scanning.</summary>
internal static class InterpolatedStringBoundary
{
    private enum Part { Text, Hole, Format }

    private sealed class Frame(bool verbatim)
    {
        internal readonly bool Verbatim = verbatim;
        internal Part Current;
        internal int Depth;
    }

    internal static int PrefixLength(ReadOnlySpan<char> source)
    {
        if (source.StartsWith("$@\"") || source.StartsWith("@$\""))
            return 3;
        return source.StartsWith("$\"") && !source.StartsWith("$\"\"\"") ? 2 : 0;
    }

    internal static (int End, bool Closed) FindEnd(string source, int start, int prefixLength)
    {
        var frames = new Stack<Frame>();
        frames.Push(new Frame(prefixLength == 3));
        for (int position = start + prefixLength; position < source.Length; position++)
        {
            var frame = frames.Peek();
            char c = source[position];
            char next = position + 1 < source.Length ? source[position + 1] : '\0';
            if (frame.Current != Part.Hole)
            {
                if (!frame.Verbatim && CSharpTrivia.IsNewline(c))
                    return (position, false);
                if ((!frame.Verbatim && c == '\\') || (frame.Verbatim && c == '"' && next == '"'))
                {
                    if (frame.Verbatim || !CSharpTrivia.IsNewline(next))
                        position++;
                }
                else if (c == '"')
                {
                    frames.Pop();
                    if (frames.Count == 0)
                        return (position + 1, true);
                }
                else if (c == '}' && frame.Current == Part.Format)
                    frame.Current = Part.Text;
                else if (c is ('{' or '}') && next == c)
                    position++;
                else if (c == '{' && frame.Current == Part.Text)
                    frame.Current = Part.Hole;
                continue;
            }

            int nestedPrefix = c is '$' or '@' ? PrefixLength(source.AsSpan(position)) : 0;
            if (nestedPrefix != 0)
            {
                frames.Push(new Frame(nestedPrefix == 3));
                position += nestedPrefix - 1;
            }
            else if (c == '@' && next == '"')
                position = SkipQuoted(source, position + 1, verbatim: true) - 1;
            else if (c is '"' or '\'')
                position = SkipQuoted(source, position, verbatim: false) - 1;
            else if (c == '/' && next == '*')
            {
                int end = source.IndexOf("*/", position + 2, StringComparison.Ordinal);
                position = end < 0 ? source.Length : end + 1;
            }
            else if (c == '/' && next == '/')
            {
                while (position + 1 < source.Length && !CSharpTrivia.IsNewline(source[position + 1]))
                    position++;
            }
            else if (c is '(' or '[' or '{')
                frame.Depth++;
            else if (frame.Depth == 0 && c == '}')
                frame.Current = Part.Text;
            else if (frame.Depth > 0 && c is (')' or ']' or '}'))
                frame.Depth--;
            else if (frame.Depth == 0 && c == ':')
                frame.Current = Part.Format;
        }
        return (source.Length, false);
    }

    private static int SkipQuoted(string source, int start, bool verbatim)
    {
        char quote = source[start];
        int position = start + 1;
        while (position < source.Length)
        {
            char c = source[position++];
            if (!verbatim && CSharpTrivia.IsNewline(c))
                return position - 1;
            if (!verbatim && c == '\\' && position < source.Length && !CSharpTrivia.IsNewline(source[position]))
                position++;
            else if (c == quote)
            {
                if (!verbatim || position == source.Length || source[position] != quote)
                    return position;
                position++;
            }
        }
        return position;
    }
}
