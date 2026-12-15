using Nitrogen;

namespace CSNitrogen.Syntax;

/// <summary>
/// The <c>scan(PatternCombinator)</c> test of <c>LogicalPatterns.ngr</c>: whether the pattern starting
/// here holds an <c>and</c> or <c>or</c> at its own level. A compound pattern is otherwise found by
/// parsing a whole primary pattern inside a lookahead, which fails at the missing combinator for every
/// plain <c>x is Foo</c>, and the pattern is then parsed again.
/// </summary>
/// <remarks>
/// The scan skips trivia, balanced <c>( [ {</c> groups and literals whole, and accepts at a run of ASCII
/// letters, digits and underscores that is <c>and</c> or <c>or</c>. It rejects at a token that cannot
/// be inside a pattern at its own level and so ends it: a closing bracket, <c>;</c>, a <c>:</c> that is
/// not <c>::</c>, <c>=</c>, <c>==</c>, <c>!=</c>, <c>=&gt;</c>, <c>&amp;&amp;</c>, <c>||</c> and
/// <c>??</c>. Commas, <c>&lt;</c>, <c>&gt;</c>, <c>?</c> and every other token can belong to a type,
/// constant or relational pattern, so the scan reads on past them, and past words: a constant may be
/// named <c>when</c>. It never rejects a pattern with a combinator; it may accept one that has none,
/// which is parsed as before.
/// </remarks>
internal static class PatternBoundary
{
    /// <summary>The end of an <c>and</c> or <c>or</c> at the pattern's level, or -1.</summary>
    internal static int FindPatternCombinator(ref BoundaryInput input)
    {
        int at = input.Start;
        while (true)
        {
            at = LambdaBoundary.SkipTrivia(input, at);
            if (at < 0 || !input.TryRead(at, out char c)) return -1;
            bool hasNext = input.TryRead(at + 1, out char next);
            switch (c)
            {
                case '(' or '[' or '{':
                    at = LambdaBoundary.SkipGroup(input, at);
                    if (at < 0) return -1;
                    continue;
                case ')' or ']' or '}' or ';':
                    return -1;
                case ':':
                    if (!hasNext || next != ':') return -1;
                    at += 2;
                    continue;
                case '=':
                    return -1;
                case '!' or '<' or '>':
                    if (hasNext && next == '=')
                    {
                        if (c == '!') return -1;
                        at += 2;
                    }
                    else
                        at++;
                    continue;
                case '&' or '|' or '?':
                    if (hasNext && next == c) return -1;
                    at++;
                    continue;
            }
            if (DeclarationBoundary.IsAsciiWord(c))
            {
                int word = at;
                while (input.TryRead(at, out char part) && DeclarationBoundary.IsAsciiWord(part)) at++;
                if (DeclarationBoundary.IsText(input, word, at, "and") || DeclarationBoundary.IsText(input, word, at, "or"))
                    return at;
                continue;
            }
            at = LambdaBoundary.SkipLiteralOrChar(input, at, c);
            if (at < 0) return -1;
        }
    }
}
