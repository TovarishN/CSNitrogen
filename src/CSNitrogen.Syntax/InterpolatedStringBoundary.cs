using Nitrogen;

namespace CSNitrogen.Syntax;

/// <summary>Finds string boundaries for directive scanning and interpolation parsing.</summary>
internal ref struct InterpolatedStringBoundary
{
    internal readonly record struct Opening(int Length, bool Verbatim = false, int QuoteWidth = 0, int BraceWidth = 0)
    {
        internal bool IsRaw => QuoteWidth != 0;
    }

    private enum Part { Text, Hole, Format }

    private struct Frame(Opening opening, bool multiline)
    {
        internal readonly Opening Opening = opening;
        internal readonly bool Multiline = multiline;
        internal Part Current;
        internal int Depth;
    }

    private readonly ReadOnlySpan<char> _source;
    private readonly BoundaryInput _tracked;
    private readonly bool _tracking;

    private InterpolatedStringBoundary(ReadOnlySpan<char> source) => _source = source;

    private InterpolatedStringBoundary(BoundaryInput source)
    {
        _tracked = source;
        _tracking = true;
    }

    internal static Opening FindOpening(ReadOnlySpan<char> source, bool allowRaw) =>
        new InterpolatedStringBoundary(source).FindOpening(0, allowRaw);

    internal static bool StartsOpening(string source, int position, bool allowRaw) =>
        new InterpolatedStringBoundary(source).StartsOpening(position, allowRaw);

    internal static (int End, bool Closed) FindEnd(string source, int start, Opening opening, bool allowRaw)
    {
        var scanner = new InterpolatedStringBoundary(source);
        int body = start + opening.Length;
        return scanner.Scan(body, scanner.CreateFrame(body, opening), allowRaw);
    }

    internal static int FindHoleEnd(ref BoundaryInput input)
    {
        var scanner = new InterpolatedStringBoundary(input);
        // A default opening represents the caller's hole, outside any nested literal.
        var (end, found) = scanner.Scan(input.Start, new Frame { Current = Part.Hole }, allowRaw: true);
        return found ? end : -1;
    }

    /// <summary>
    /// The interpolated, verbatim or raw string literal opening at <paramref name="at"/>, read through
    /// the tracked input: whether one opens there, and its end when it is closed.
    /// </summary>
    internal static (bool Opens, int End, bool Closed) TrackedLiteral(BoundaryInput input, int at)
    {
        var scanner = new InterpolatedStringBoundary(input);
        if (!scanner.StartsOpening(at, allowRaw: true)) return (false, at, false);
        var opening = scanner.FindOpening(at, allowRaw: true);
        if (opening.Length == 0) return (false, at, false);
        int body = at + opening.Length;
        var (end, closed) = scanner.Scan(body, scanner.CreateFrame(body, opening), allowRaw: true);
        return (true, end, closed);
    }

    private Opening FindOpening(int position, bool allowRaw)
    {
        if (allowRaw)
        {
            int markers = RunEnd(position, '$');
            int end = RunEnd(markers, '"');
            if (end - markers >= 3)
                return new(end - position, QuoteWidth: end - markers, BraceWidth: markers - position);
        }

        char first = Read(position);
        char second = Read(position + 1);
        if ((first == '$' && second == '@' || first == '@' && second == '$') && Read(position + 2) == '"')
            return new(3, Verbatim: true);
        return first == '$' && second == '"' && (Read(position + 2) != '"' || Read(position + 3) != '"')
            ? new(2) : default;
    }

    private (int End, bool Closed) Scan(int position, Frame frame, bool allowRaw)
    {
        Stack<Frame>? parents = null;
        for (; TryRead(position, out char c); position++)
        {
            if (frame.Opening.Length == 0 && frame.Depth == 0 && c is ':' or '}')
                return (position, true);

            char next = Read(position + 1);
            if (frame.Current != Part.Hole)
            {
                if (frame.Opening.IsRaw)
                {
                    if (frame.Current == Part.Text && !frame.Multiline && IsNewline(c))
                        return (position, false);

                    if (c == '"')
                    {
                        int end = RunEnd(position, '"');
                        if (end - position >= frame.Opening.QuoteWidth)
                        {
                            if (parents is null || !parents.TryPop(out frame))
                                return (end, true);
                        }
                        position = end - 1;
                    }
                    else if (frame.Opening.BraceWidth > 0 && c == '{' && frame.Current == Part.Text)
                    {
                        int end = RunEnd(position, '{');
                        if (end - position >= frame.Opening.BraceWidth)
                            frame.Current = Part.Hole;
                        position = end - 1;
                    }
                    else if (c == '}' && frame.Current == Part.Format)
                    {
                        int length = RunEnd(position, '}') - position;
                        frame.Current = Part.Text;
                        position += Math.Min(length, frame.Opening.BraceWidth) - 1;
                    }
                    continue;
                }

                bool verbatim = frame.Opening.Verbatim;
                if (!verbatim && IsNewline(c))
                    return (position, false);
                if ((!verbatim && c == '\\') || (verbatim && c == '"' && next == '"'))
                {
                    if (verbatim || !IsNewline(next))
                        position++;
                }
                else if (c == '"')
                {
                    if (parents is null || !parents.TryPop(out frame))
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

            var nested = StartsOpening(position, allowRaw)
                ? FindOpening(position, allowRaw)
                : default;
            if (nested.Length != 0)
            {
                (parents ??= new()).Push(frame);
                frame = CreateFrame(position + nested.Length, nested);
                position += nested.Length - 1;
            }
            else if (c == '@' && next == '"')
                position = SkipQuoted(position + 1, verbatim: true) - 1;
            else if (c is '"' or '\'')
                position = SkipQuoted(position, verbatim: false) - 1;
            else if (c == '/' && next == '*')
            {
                position += 2;
                while (TryRead(position, out char comment))
                {
                    if (comment == '*' && Read(position + 1) == '/')
                    {
                        position++;
                        break;
                    }
                    position++;
                }
                if (!TryRead(position, out _))
                    return (position, false);
            }
            else if (c == '/' && next == '/')
            {
                while (TryRead(position + 1, out char comment) && !IsNewline(comment))
                    position++;
            }
            else if (c is '(' or '[' or '{')
                frame.Depth++;
            else if (frame.Depth == 0 && c == '}')
            {
                int width = frame.Opening.IsRaw ? frame.Opening.BraceWidth : 1;
                int length = frame.Opening.IsRaw ? RunEnd(position, '}') - position : 1;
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
        return (position, false);
    }

    private bool StartsOpening(int position, bool allowRaw) =>
        Read(position) switch
        {
            '@' => true,
            '$' => !allowRaw || position == (_tracking ? _tracked.Start : 0) || Read(position - 1) != '$',
            '"' => allowRaw,
            _ => false,
        };

    private Frame CreateFrame(int start, Opening opening)
    {
        if (!opening.IsRaw)
            return new(opening, false);
        for (int position = start; TryRead(position, out char current); position++)
        {
            if (IsNewline(current))
                return new(opening, true);
            if (!char.IsWhiteSpace(current))
                break;
        }
        return new(opening, false);
    }

    private int RunEnd(int position, char character)
    {
        while (TryRead(position, out char current) && current == character)
            position++;
        return position;
    }

    private int SkipQuoted(int start, bool verbatim)
    {
        char quote = Read(start);
        int position = start + 1;
        while (TryRead(position, out char c))
        {
            if (!verbatim && IsNewline(c))
                return position;
            position++;
            if (!verbatim && c == '\\' && TryRead(position, out char escaped) && !IsNewline(escaped))
                position++;
            else if (c == quote)
            {
                if (!verbatim || Read(position) != quote)
                    return position;
                position++;
            }
        }
        return position;
    }

    private char Read(int position) => TryRead(position, out char value) ? value : '\0';

    private bool TryRead(int position, out char value)
    {
        if (_tracking)
            return _tracked.TryRead(position, out value);
        if ((uint)position < (uint)_source.Length)
        {
            value = _source[position];
            return true;
        }
        value = default;
        return false;
    }

    private static bool IsNewline(char value) => value is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029';
}
