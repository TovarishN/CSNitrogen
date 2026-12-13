using Nitrogen;

namespace CSNitrogen.Syntax;

/// <summary>
/// The <c>scan(LambdaArrow)</c> test of <c>Lambdas.ngr</c>: whether a lambda's <c>=&gt;</c> can follow
/// a head starting here. A failed lambda attempt otherwise parses a whole return type and parameter
/// list before the missing arrow rejects it, as in every call <c>Foo(a, b)</c>.
/// </summary>
/// <remarks>
/// The scan is conservative: it never rejects a head that a lambda grammar of any profile accepts,
/// and it may accept text that the grammar then rejects. It skips trivia; words (identifiers,
/// keywords, any non-ASCII character, <c>\u</c> escapes); <c>. : ? * @</c>; <c>&lt; &gt;</c>, with a
/// <c>,</c> only inside them; and balanced <c>[…]</c> and <c>(…)</c> groups, whose literals and
/// comments it skips whole. After a parenthesized group only <c>=&gt;</c>, another group, or the
/// <c>?</c>, <c>[</c> or <c>*</c> of a tuple return type may follow. Both rules keep the scan from
/// running through argument lists and initializers that are not lambda heads.
/// </remarks>
internal static class LambdaBoundary
{
    /// <summary>The end of the <c>=&gt;</c>, or -1.</summary>
    internal static int FindArrow(ref BoundaryInput input)
    {
        int at = input.Start;
        // Open '<' of a generic return type: only there may a ',' appear.
        int angles = 0;
        bool afterParens = false;
        while (true)
        {
            at = SkipTrivia(input, at);
            if (at < 0 || !input.TryRead(at, out char c)) return -1;
            if (afterParens && c is not ('=' or '(' or '[' or '?' or '*')) return -1;
            switch (c)
            {
                case '=':
                    return input.TryRead(at + 1, out char next) && next == '>' ? at + 2 : -1;
                case '(':
                    at = SkipGroup(input, at);
                    if (at < 0) return -1;
                    afterParens = true;
                    break;
                case '[':
                    at = SkipGroup(input, at);
                    if (at < 0) return -1;
                    break;
                case '<':
                    angles++;
                    at++;
                    break;
                case '>' when angles > 0:
                    angles--;
                    at++;
                    break;
                case ',' when angles > 0:
                case '.' or ':' or '?' or '*' or '@':
                    at++;
                    break;
                default:
                    if (!IsWord(c)) return -1;
                    while (input.TryRead(at, out char part) && IsWord(part)) at++;
                    break;
            }
        }
    }

    /// <summary>Identifier characters; any non-ASCII character counts, so Unicode names pass.</summary>
    private static bool IsWord(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '\\' or >= '\u0080';

    private static bool IsNewline(char c) => c is '\r' or '\n' or '\u0085' or '\u2028' or '\u2029';

    /// <summary>The position after whitespace and comments; -1 inside an unclosed comment.</summary>
    private static int SkipTrivia(BoundaryInput input, int at)
    {
        while (input.TryRead(at, out char c))
        {
            if (c is ' ' or '\t' or '\v' or '\f' || IsNewline(c))
            {
                at++;
                continue;
            }
            if (c != '/' || !input.TryRead(at + 1, out char second)) break;
            if (second == '/')
            {
                while (input.TryRead(at, out char comment) && !IsNewline(comment)) at++;
            }
            else if (second == '*')
            {
                at += 2;
                while (true)
                {
                    if (!input.TryRead(at, out char comment)) return -1;
                    if (comment == '*' && input.TryRead(at + 1, out char slash) && slash == '/') break;
                    at++;
                }
                at += 2;
            }
            else
                break;
        }
        return at;
    }

    /// <summary>
    /// The end of the bracketed group opening at <paramref name="at"/>, counting <c>( [ {</c> against
    /// <c>) ] }</c>; -1 when it does not close. A lambda head's groups nest properly, so the count ends
    /// where a matching stack would.
    /// </summary>
    private static int SkipGroup(BoundaryInput input, int at)
    {
        int depth = 1;
        at++;
        while (depth > 0)
        {
            at = SkipTrivia(input, at);
            if (at < 0 || !input.TryRead(at, out char c)) return -1;
            if (c is '(' or '[' or '{')
            {
                depth++;
                at++;
            }
            else if (c is ')' or ']' or '}')
            {
                depth--;
                at++;
            }
            else if (c == '@' && input.TryRead(at + 1, out char quote) && quote == '"')
            {
                at = SkipVerbatim(input, at + 2);
                if (at < 0) return -1;
            }
            else if (c is '@' or '$' || c == '"' && IsRawOpening(input, at))
            {
                var (opens, end, closed) = InterpolatedStringBoundary.TrackedLiteral(input, at);
                if (opens && !closed) return -1;
                at = opens ? end : at + 1;
            }
            else if (c is '"' or '\'')
            {
                at = SkipQuoted(input, at, c);
                if (at < 0) return -1;
            }
            else
                at++;
        }
        return at;
    }

    private static bool IsRawOpening(BoundaryInput input, int at) =>
        input.TryRead(at + 1, out char second) && second == '"' && input.TryRead(at + 2, out char third) && third == '"';

    /// <summary>The end of the verbatim string whose body starts at <paramref name="at"/>; -1 when unclosed.</summary>
    private static int SkipVerbatim(BoundaryInput input, int at)
    {
        while (input.TryRead(at, out char c))
        {
            if (c != '"') at++;
            else if (input.TryRead(at + 1, out char next) && next == '"') at += 2;
            else return at + 1;
        }
        return -1;
    }

    /// <summary>The end of the regular string or character literal opening at <paramref name="at"/>; -1 when unclosed.</summary>
    private static int SkipQuoted(BoundaryInput input, int at, char quote)
    {
        at++;
        while (input.TryRead(at, out char c))
        {
            if (c == '\\') at += 2;
            else if (IsNewline(c)) return -1;
            else if (c == quote) return at + 1;
            else at++;
        }
        return -1;
    }
}
