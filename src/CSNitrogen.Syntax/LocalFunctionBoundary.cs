using Nitrogen;

namespace CSNitrogen.Syntax;

/// <summary>
/// The <c>scan(LocalFunctionName)</c> test of <c>LocalFunctions.ngr</c>: whether a local function's
/// name can start here, after its modifiers and return type, followed by its <c>(</c> or <c>&lt;</c>;
/// and the <c>scan(VariableName)</c> test of <c>Statements.ngr</c>: whether a variable's name can
/// follow a type here, followed by <c>=</c>, <c>;</c> or <c>,</c>. Every statement is otherwise tried
/// as a local function and as a variable declaration first, and each attempt parses a type before
/// the missing name rejects it, as in every call <c>a.B(c);</c>.
/// </summary>
/// <remarks>
/// A local function header is modifiers, a return type, then a name followed by <c>(</c> or
/// <c>&lt;</c>, and a variable declaration is a type, then a name followed by <c>=</c>, <c>;</c> or
/// <c>,</c>. The scan reads words, <c>&lt; &gt; , . : ? *</c> and balanced <c>[…]</c> and
/// <c>(…)</c> groups, and it accepts at a word followed by what follows the name when the token
/// before the word can end a return type: a word other than a statement keyword such as
/// <c>return</c>, or <c>&gt; ? * ) ]</c>. It rejects at a word that cannot be such a name and is
/// followed by <c>(</c>, as a call <c>Foo(a)</c> or <c>if (x)</c>, unless the word is a modifier
/// that a tuple return type may follow; at a <c>(</c> that cannot open a tuple type; and at any
/// other character, as <c>= ; { } + "</c> after anything but a name. A non-ASCII character, a <c>\</c> escape or a <c>#</c>
/// ends the scan with acceptance, since whether it is a space or part of a name depends on the
/// profile. So the scan never rejects a header that the grammar of any profile accepts; it may accept
/// a statement that the grammar then rejects, as <c>await Foo(a)</c>.
/// </remarks>
internal static class LocalFunctionBoundary
{
    private static readonly string[] Modifiers = ["static", "async", "unsafe", "extern", "ref", "readonly"];

    // Reserved words that a statement may put before a call but that cannot end a type.
    private static readonly string[] StatementWords = ["return", "throw", "new", "case", "goto", "else", "is", "as", "in", "out"];

    private enum Last
    {
        Start,
        Modifier,
        TypeEnd,
        Other,
    }

    /// <summary>The end of the name's <c>(</c> or <c>&lt;</c>, or -1.</summary>
    internal static int FindLocalFunctionName(ref BoundaryInput input) => FindName(input, "(<");

    /// <summary>The end of the <c>=</c>, <c>;</c> or <c>,</c> after a variable's name, or -1.</summary>
    internal static int FindVariableName(ref BoundaryInput input) => FindName(input, "=;,");

    private static int FindName(BoundaryInput input, string follows)
    {
        int at = input.Start;
        Last last = Last.Start;
        while (true)
        {
            at = LambdaBoundary.SkipTrivia(input, at);
            if (at < 0 || !input.TryRead(at, out char c)) return -1;
            if (c is >= '\u0080' or '\\' or '#') return at + 1;
            if (IsAsciiWord(c) || c == '@')
            {
                bool verbatim = c == '@';
                int word = verbatim ? at + 1 : at;
                at++;
                while (input.TryRead(at, out char part) && IsAsciiWord(part)) at++;
                if (input.TryRead(at, out char joined) && joined is >= '\u0080' or '\\') return at + 1;
                int next = LambdaBoundary.SkipTrivia(input, at);
                if (next < 0 || !input.TryRead(next, out char after)) return -1;
                if (follows.Contains(after) && last is Last.TypeEnd or Last.Modifier) return next + 1;
                bool modifier = !verbatim && IsOneOf(input, word, at, Modifiers);
                if (after == '(' && !modifier) return -1;
                last = modifier ? Last.Modifier : !verbatim && IsOneOf(input, word, at, StatementWords) ? Last.Other : Last.TypeEnd;
                at = next;
                continue;
            }
            switch (c)
            {
                case '(' when last is Last.TypeEnd:
                    return -1;
                case '(' or '[':
                    at = LambdaBoundary.SkipGroup(input, at);
                    if (at < 0) return -1;
                    last = Last.TypeEnd;
                    break;
                case '>' or '?' or '*':
                    last = Last.TypeEnd;
                    at++;
                    break;
                case '<' or ',' or '.' or ':':
                    last = Last.Other;
                    at++;
                    break;
                default:
                    return -1;
            }
        }
    }

    private static bool IsAsciiWord(char c) => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_';

    private static bool IsOneOf(BoundaryInput input, int start, int end, string[] words)
    {
        foreach (string text in words)
        {
            if (end - start != text.Length) continue;
            int i = 0;
            while (i < text.Length && input.TryRead(start + i, out char c) && c == text[i]) i++;
            if (i == text.Length) return true;
        }
        return false;
    }
}
