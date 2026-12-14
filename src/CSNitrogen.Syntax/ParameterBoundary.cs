using Nitrogen;

namespace CSNitrogen.Syntax;

/// <summary>
/// The <c>scan(ParameterArrayKeyword)</c> test of <c>Attributes.ngr</c>: whether a parameter list
/// starting here holds a <c>params</c>. Every list is otherwise parsed first as fixed parameters
/// followed by a parameter array, and the attempt reads every parameter before the missing array
/// rejects it and the list is parsed again.
/// </summary>
/// <remarks>
/// Every parameter array form starts, after its attribute sections, with the word <c>params</c> at the
/// list's own level. The scan skips trivia, balanced <c>( [ {</c> groups (attribute sections, default
/// values), and literals whole, and it accepts at a run of ASCII letters, digits and underscores that
/// is <c>params</c>. It rejects at the list's closing bracket. So it never rejects a list that the
/// grammar parses with a parameter array; it may accept one that holds <c>@params</c>.
/// </remarks>
internal static class ParameterBoundary
{
    /// <summary>The end of a <c>params</c> in the parameter list, or -1.</summary>
    internal static int FindParamsKeyword(ref BoundaryInput input)
    {
        int at = input.Start;
        while (true)
        {
            at = LambdaBoundary.SkipTrivia(input, at);
            if (at < 0 || !input.TryRead(at, out char c)) return -1;
            if (c is '(' or '[' or '{')
            {
                at = LambdaBoundary.SkipGroup(input, at);
                if (at < 0) return -1;
            }
            else if (c is ')' or ']' or '}')
                return -1;
            else if (DeclarationBoundary.IsAsciiWord(c))
            {
                int word = at;
                while (input.TryRead(at, out char part) && DeclarationBoundary.IsAsciiWord(part)) at++;
                if (DeclarationBoundary.IsText(input, word, at, "params")) return at;
            }
            else
            {
                at = LambdaBoundary.SkipLiteralOrChar(input, at, c);
                if (at < 0) return -1;
            }
        }
    }
}
