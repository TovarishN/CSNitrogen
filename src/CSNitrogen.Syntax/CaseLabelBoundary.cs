using Nitrogen;

namespace CSNitrogen.Syntax;

/// <summary>
/// The <c>scan(ConstantCaseLabel)</c> test of <c>Statements.ngr</c>: whether a switch label is
/// <c>case</c> followed by a plain dotted name and <c>:</c>, as in <c>case SyntaxKind.Plus:</c>. Every
/// label is otherwise tried first as each pattern label (declaration, guarded constant, recursive,
/// logical and type patterns), and a plain constant name fails all of them before the constant label
/// parses it.
/// </summary>
/// <remarks>
/// No pattern label parses that shape: a declaration pattern needs a designation after its type, a
/// guarded constant needs <c>when</c>, a type pattern rejects a name that could be a constant, and
/// every other pattern needs a combinator or a bracket before the <c>:</c>. The scan accepts only ASCII
/// names, rejects the reserved keywords and the contextual words a pattern can start with, and rejects
/// <c>::</c>. Whatever it rejects is parsed as before, so it may only reject too much.
/// </remarks>
internal static class CaseLabelBoundary
{
    private static readonly string[] RejectedWords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
        "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
        "void", "volatile", "while", "var", "not", "and", "or", "when", "_", "nameof", "dynamic",
        "nint", "nuint", "scoped", "global",
    ];

    /// <summary>The end of the label's <c>:</c> when its value is a plain dotted name, or -1.</summary>
    internal static int FindConstantNameLabel(ref BoundaryInput input)
    {
        int at = LambdaBoundary.SkipTrivia(input, input.Start);
        if (at < 0) return -1;
        int end = WordEnd(input, at);
        if (!DeclarationBoundary.IsText(input, at, end, "case")) return -1;
        at = end;
        while (true)
        {
            at = LambdaBoundary.SkipTrivia(input, at);
            if (at < 0 || !input.TryRead(at, out char first) || !(char.IsAsciiLetter(first) || first == '_'))
                return -1;
            end = WordEnd(input, at);
            foreach (string word in RejectedWords)
                if (DeclarationBoundary.IsText(input, at, end, word)) return -1;
            at = LambdaBoundary.SkipTrivia(input, end);
            if (at < 0 || !input.TryRead(at, out char c)) return -1;
            if (c == '.')
            {
                at++;
                continue;
            }
            if (c == ':' && !(input.TryRead(at + 1, out char next) && next == ':')) return at + 1;
            return -1;
        }
    }

    private static int WordEnd(BoundaryInput input, int at)
    {
        while (input.TryRead(at, out char c) && DeclarationBoundary.IsAsciiWord(c)) at++;
        return at;
    }
}
