using CSNitrogen.Parsing;

namespace CSNitrogen.Preprocessing;

/// <summary>Finds string boundaries for directive scanning. The grammar validates the contents.</summary>
internal static class InterpolatedStringBoundary
{
    internal readonly record struct Opening(int Length, bool Verbatim = false, int QuoteWidth = 0, int BraceWidth = 0)
    {
        internal bool IsRaw => QuoteWidth != 0;
    }

    private enum Part { Text, Hole, Format }

    private sealed class Frame(Opening opening, bool multiline)
    {
        internal readonly Opening Opening = opening;
        internal readonly bool Multiline = multiline;
        internal Part Current;
        internal int Depth;
    }

    internal static Opening FindOpening(ReadOnlySpan<char> source, bool allowRaw)
    {
        if (allowRaw)
        {
            int markers = RunEnd(source, 0, '$');
            int end = RunEnd(source, markers, '"');
            if (end - markers >= 3)
                return new(end, QuoteWidth: end - markers, BraceWidth: markers);
        }

        if (source.StartsWith("$@\"") || source.StartsWith("@$\""))
            return new(3, Verbatim: true);
        return source.StartsWith("$\"") && !source.StartsWith("$\"\"\"") ? new(2) : default;
    }

    internal static (int End, bool Closed) FindEnd(string source, int start, Opening opening, bool allowRaw)
    {
        var frames = new Stack<Frame>();
        frames.Push(CreateFrame(source, start, opening));
        for (int position = start + opening.Length; position < source.Length; position++)
        {
            var frame = frames.Peek();
            char c = source[position];
            char next = position + 1 < source.Length ? source[position + 1] : '\0';
            if (frame.Current != Part.Hole)
            {
                if (frame.Opening.IsRaw)
                {
                    if (frame.Current == Part.Text && !frame.Multiline && CSharpTrivia.IsNewline(c))
                        return (position, false);

                    if (c == '"')
                    {
                        int end = RunEnd(source, position, '"');
                        if (end - position >= frame.Opening.QuoteWidth)
                        {
                            frames.Pop();
                            if (frames.Count == 0)
                                return (end, true);
                        }
                        position = end - 1;
                    }
                    else if (frame.Opening.BraceWidth > 0 && c == '{' && frame.Current == Part.Text)
                    {
                        int end = RunEnd(source, position, '{');
                        if (end - position >= frame.Opening.BraceWidth)
                            frame.Current = Part.Hole;
                        position = end - 1;
                    }
                    else if (c == '}' && frame.Current == Part.Format)
                    {
                        int length = RunEnd(source, position, '}') - position;
                        frame.Current = Part.Text;
                        position += Math.Min(length, frame.Opening.BraceWidth) - 1;
                    }
                    continue;
                }

                bool verbatim = frame.Opening.Verbatim;
                if (!verbatim && CSharpTrivia.IsNewline(c))
                    return (position, false);
                if ((!verbatim && c == '\\') || (verbatim && c == '"' && next == '"'))
                {
                    if (verbatim || !CSharpTrivia.IsNewline(next))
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

            var nested = StartsOpening(source, position, allowRaw)
                ? FindOpening(source.AsSpan(position), allowRaw)
                : default;
            if (nested.Length != 0)
            {
                frames.Push(CreateFrame(source, position, nested));
                position += nested.Length - 1;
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
            {
                int width = frame.Opening.IsRaw ? frame.Opening.BraceWidth : 1;
                int length = frame.Opening.IsRaw ? RunEnd(source, position, '}') - position : 1;
                // Even a too-short run closes the scanner's hole. The grammar rejects it,
                // but an unterminated single-line literal must still end at the next newline.
                frame.Current = Part.Text;
                position += Math.Min(length, width) - 1;
            }
            else if (frame.Depth > 0 && c is (')' or ']' or '}'))
                frame.Depth--;
            else if (frame.Depth == 0 && c == ':')
                frame.Current = Part.Format;
        }
        return (source.Length, false);
    }

    internal static bool StartsOpening(string source, int position, bool allowRaw) =>
        source[position] switch
        {
            '@' => true,
            '$' => !allowRaw || position == 0 || source[position - 1] != '$',
            '"' => allowRaw,
            _ => false,
        };

    private static Frame CreateFrame(string source, int start, Opening opening)
    {
        if (!opening.IsRaw)
            return new(opening, false);
        for (int position = start + opening.Length; position < source.Length; position++)
        {
            if (CSharpTrivia.IsNewline(source[position]))
                return new(opening, true);
            if (!char.IsWhiteSpace(source[position]))
                break;
        }
        return new(opening, false);
    }

    private static int RunEnd(ReadOnlySpan<char> source, int position, char character)
    {
        while (position < source.Length && source[position] == character)
            position++;
        return position;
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
