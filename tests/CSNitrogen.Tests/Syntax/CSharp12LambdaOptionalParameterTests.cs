using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp12LambdaOptionalParameterTests
{
    [Theory]
    [InlineData("(int x = 1) => x")]
    [InlineData("(int x, int y = 2) => x + y")]
    [InlineData("([A] int x, int y = 2) => x + y")]
    [InlineData("static int (int x = 1) => x")]
    [InlineData("async (int x = 1) => await System.Threading.Tasks.Task.FromResult(x)")]
    [InlineData("(in int x = 1) => x")]
    [InlineData("(ref readonly int x = 1) => x")]
    [InlineData("(params int[] xs) => xs.Length")]
    [InlineData("([A] params string?[]? xs) => xs?.Length")]
    [InlineData("(int x = 1, params int[] xs) => x + xs.Length")]
    [InlineData("(params int[][,] xs) => xs.Length")]
    public void Defaults_and_parameter_arrays_start_in_csharp12(string expression)
    {
        using var prior = Parse(expression, "CSharp11");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp12", "CSharp13", "CSharp14" })
        {
            using var current = Parse(expression, profile);
            Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        }
    }

    [Theory]
    [InlineData("(int x = 1, int y) => x + y")]
    [InlineData("(ref int x = 1) => x")]
    [InlineData("(out int x = 1) => x = 1")]
    [InlineData("(x = 1) => x")]
    [InlineData("(params int[,][] xs) => xs.Length")]
    [InlineData("(params int[,]? xs) => xs?.Length")]
    [InlineData("(params int[] xs, int n) => n")]
    [InlineData("(params int[] xs = null) => 0")]
    [InlineData("delegate(int x = 1) { return x; }")]
    [InlineData("delegate(params int[] xs) { return xs.Length; }")]
    public void Invalid_signatures_report_diagnostics(string expression)
    {
        using var parsed = Parse(expression, "CSharp12");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_module_composes_over_csharp11()
    {
        string source = Source("(int x = 1, params int[] xs) => x + xs.Length");
        var builder = CSharp11Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp11Composition.Start);
        using var current = builder.Add(LambdaOptionalParametersModule.Instance).Build().Parse(source, CSharp11Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        Assert.Single(Enumerable.Range(0, current.Tree.NodeCount),
            node => OptionalLambdaSignatureAttributedLambdaSignature.Is(current.Tree, node));

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp12").Profile);
        Assert.Contains("csharp12.lambda-optional-parameters", profile.Features);
        Assert.DoesNotContain("csharp-12.0.lambda-optional-parameters", profile.MissingFeatures);
    }

    [Fact]
    public void Incremental_default_edit_matches_fresh_parsing()
    {
        string before = Source("(int x) => x");
        string after = Source("(int x = 1) => x");
        var request = new ParseRequest(after, "CSharp12", "lambda-defaults.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        Assert.True(original.Accepted);
        Assert.True(changed.Accepted);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.Single(Enumerable.Range(0, original.Tree.NodeCount),
            node => LambdaExplicitSignatureNode.Is(original.Tree, node));
        Assert.Single(Enumerable.Range(0, changed.Tree.NodeCount),
            node => OptionalLambdaSignatureAttributedLambdaSignature.Is(changed.Tree, node));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string expression, string profile) =>
        CSharpParser.Parse(new(Source(expression), profile, "lambda-defaults.cs", []));

    private static string Source(string expression) =>
        $"class C {{ void M() {{ var f = {expression}; }} }} class A : System.Attribute {{}}";
}
