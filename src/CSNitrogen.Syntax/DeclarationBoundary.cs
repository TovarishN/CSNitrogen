using Nitrogen;

namespace CSNitrogen.Syntax;

/// <summary>
/// The <c>scan(TypeKeyword)</c>, <c>scan(AsyncModifier)</c> and <c>scan(FixedKeyword)</c> tests of
/// <c>Declarations.ngr</c> and its extensions: whether a declaration header starting here reaches a
/// type keyword, an <c>async</c> modifier, or the <c>fixed</c> of a fixed-size buffer. Every member is otherwise tried as each kind of type declaration, and each
/// attempt parses the member's attributes and modifiers again before its keyword rejects it.
/// </summary>
/// <remarks>
/// A header is attribute sections, then words: modifiers, a <c>ref</c>, then the keyword. The scan
/// skips trivia, balanced <c>[…]</c> attribute sections before the first word (their literals and
/// comments whole), and words, and it stops at anything else. A target matches a whole run of ASCII
/// letters, digits and underscores. Any other character a name may hold (non-ASCII, <c>@</c>,
/// <c>\</c>) separates runs without ending the header, since whether a non-ASCII character is a
/// space or part of a name depends on the profile's Unicode policy: <c>class&#x2000;C</c> declares a
/// class, and <c>@class</c> or <c>\u0063lass</c> is a name, not a keyword. So the scan never rejects
/// a header that a declaration grammar of any profile accepts; it may accept text that the grammar
/// then rejects, as a field of a type named <c>record</c>.
/// </remarks>
internal static class DeclarationBoundary
{
    private static readonly string[] TypeKeywords = ["class", "struct", "interface", "enum", "delegate", "record", "union"];
    private static readonly string[] AsyncKeyword = ["async"];
    private static readonly string[] FixedKeywordText = ["fixed"];

    /// <summary>The end of the first type keyword in the header, or -1.</summary>
    internal static int FindTypeKeyword(ref BoundaryInput input) => FindHeaderWord(input, TypeKeywords);

    /// <summary>The end of an <c>async</c> in the header, or -1.</summary>
    internal static int FindAsyncModifier(ref BoundaryInput input) => FindHeaderWord(input, AsyncKeyword);

    /// <summary>The end of a <c>fixed</c> in the header, or -1.</summary>
    internal static int FindFixedKeyword(ref BoundaryInput input) => FindHeaderWord(input, FixedKeywordText);

    private static int FindHeaderWord(BoundaryInput input, string[] targets)
    {
        int at = input.Start;
        bool words = false;
        while (true)
        {
            at = LambdaBoundary.SkipTrivia(input, at);
            if (at < 0 || !input.TryRead(at, out char c)) return -1;
            if (c == '[' && !words)
            {
                at = LambdaBoundary.SkipGroup(input, at);
                if (at < 0) return -1;
                continue;
            }
            if (!LambdaBoundary.IsWord(c) && c != '@') return -1;
            words = true;
            if (!IsAsciiWord(c))
            {
                at++;
                continue;
            }
            int word = at;
            while (input.TryRead(at, out char part) && IsAsciiWord(part)) at++;
            foreach (string target in targets)
                if (IsText(input, word, at, target)) return at;
        }
    }

    private static bool IsAsciiWord(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';

    private static bool IsText(BoundaryInput input, int start, int end, string text)
    {
        if (end - start != text.Length) return false;
        for (int i = 0; i < text.Length; i++)
            if (!input.TryRead(start + i, out char c) || c != text[i]) return false;
        return true;
    }
}
