using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

/// <summary>
/// The <c>scan(LambdaArrow)</c> test in Lambdas.ngr rejects a lambda attempt where no <c>=&gt;</c>
/// can follow its head. It must accept every head the lambda grammar accepts, including heads whose
/// groups hold literals and comments that contain brackets or arrows.
/// </summary>
public class LambdaArrowScanTests
{
    [Theory]
    [InlineData("x => x")]
    [InlineData("() => 1")]
    [InlineData("(x, y) => x")]
    [InlineData("(int x, string y) => x")]
    [InlineData("@class => 1")]
    [InlineData("名前 => 1")]
    [InlineData("\\u0078 => 1")]
    [InlineData("x /* ) */ => x")]
    [InlineData("(x // )\n) => x")]
    [InlineData("( /* ( */ x) => x")]
    [InlineData("(string s = \")=>(\") => s")]
    [InlineData("(string s = @\"\"\")\") => s")]
    [InlineData("(string s = @\")\" + \"\"\"\n)\n\"\"\") => s")]
    [InlineData("(string s = $@\"{(1)})\") => s")]
    [InlineData("(string s = \"\"\" ) \"\"\") => s")]
    [InlineData("(string s = $\"{(1)}\") => s")]
    [InlineData("(char c = ')') => c")]
    [InlineData("(char c = '\\'') => c")]
    [InlineData("([A(\")\")] int a) => a")]
    [InlineData("([A] x) => x")]
    [InlineData("[return: A(\"]\")] int () => 1")]
    [InlineData("int[] () => null")]
    [InlineData("int[,]? () => null")]
    [InlineData("System.Collections.Generic.List<int> () => null")]
    [InlineData("System.Collections.Generic.Dictionary<int, string> () => null")]
    [InlineData("global::System.Int32 () => 1")]
    [InlineData("(int, string) () => default")]
    [InlineData("(int, int)? () => null")]
    [InlineData("(int, int)[] () => null")]
    [InlineData("ref int (ref int x) => ref x")]
    [InlineData("ref readonly int () => ref field")]
    [InlineData("async x => x")]
    [InlineData("async () => await F()")]
    [InlineData("static x => x")]
    [InlineData("static async x => x")]
    [InlineData("async static x => x")]
    [InlineData("(scoped ref int x) => 1")]
    [InlineData("(int x = 1, params int[] y) => x")]
    [InlineData("(ref x) => x")]
    public void Lambda_heads_still_parse_as_lambdas(string expression)
    {
        using var parsed = Parse(expression);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Lambdas(parsed), text => text == expression);
    }

    [Theory]
    [InlineData("F(a, b)")]
    [InlineData("F(a)(b)")]
    [InlineData("(a) + b")]
    [InlineData("(a, b)")]
    [InlineData("a < b")]
    [InlineData("G<int>(a)")]
    [InlineData("a ? b : c")]
    [InlineData("x[0]")]
    [InlineData("F(\"=>\")")]
    [InlineData("F(/* => */ a)")]
    [InlineData("(a) == b")]
    [InlineData("x switch { A.B or C.D => 1, _ => 2 }")]
    public void Look_alikes_without_an_arrow_are_not_lambdas(string expression)
    {
        using var parsed = Parse(expression);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Empty(Lambdas(parsed));
    }

    [Theory]
    [InlineData("F(x => x)", "x => x")]
    [InlineData("F(a, (b) => b)", "(b) => b")]
    [InlineData("F(a)(x => x)", "x => x")]
    [InlineData("new C { X = x => x }", "x => x")]
    [InlineData("a ? x => x : y => y", "x => x")]
    public void A_lambda_inside_a_rejected_head_is_found(string expression, string lambda)
    {
        using var parsed = Parse(expression);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Lambdas(parsed), text => text == lambda);
    }

    [Theory]
    [InlineData("CSharp3")]
    [InlineData("CSharp9")]
    [InlineData("CSharp15")]
    public void Every_lambda_profile_applies_the_scan(string profile)
    {
        using var lambda = Parse("(x) => x", profile);
        Assert.True(lambda.Accepted, string.Join(" | ", lambda.Issues));
        Assert.Contains(Lambdas(lambda), text => text == "(x) => x");
        using var call = Parse("F(x)", profile);
        Assert.True(call.Accepted, string.Join(" | ", call.Issues));
        Assert.Empty(Lambdas(call));
    }

    private static ParseDocument Parse(string expression, string profile = "CSharp15") =>
        CSharpParser.Parse(new($"class C {{ object M() {{ return {expression}; }} }}", profile, "lambda-scan.cs", []));

    private static IEnumerable<string> Lambdas(ParseDocument parsed)
    {
        var tree = parsed.Tree;
        string text = tree.Text.ToString();
        foreach (int node in Enumerable.Range(0, tree.NodeCount))
        {
            if (tree.Language!.GetKindName(tree.Kind(node)) is not { } kind || !kind.EndsWith("LambdaExpression", StringComparison.Ordinal))
                continue;
            var span = tree.Span(node);
            yield return text.Substring(span.Start, span.Length);
        }
    }
}
