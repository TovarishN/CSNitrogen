using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp13EscapeSequenceTests
{
    [Theory]
    [InlineData("'\\e'")]
    [InlineData("\"before\\e\\eafter\"")]
    [InlineData("\"a\\e\"u8")]
    [InlineData("\"a\\e\"U8")]
    [InlineData("\"\\e\".Length")]
    [InlineData("$\"\\e\"")]
    [InlineData("$\"\\e{x}\"")]
    [InlineData("$\"{x}\\e{x}\"")]
    [InlineData("$\"{x}\\e\"")]
    [InlineData("$\"{x,4:a\\e}\"")]
    [InlineData("$\"\\e{x:abc}{x:ab\\e}{x}\\e\"")]
    [InlineData("$\"value: {$\"\\e{x}\"}\"")]
    [InlineData("$\"value: {\"\\e\"}\"")]
    public void The_escape_starts_in_csharp13(string expression)
    {
        using var prior = Parse(expression, "CSharp12");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp13", "CSharp14" })
        {
            using var current = Parse(expression, profile);
            Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        }
    }

    [Theory]
    [InlineData("\"\\E\"")]
    [InlineData("'\\ea'")]
    [InlineData("\"\\e\\q\"")]
    [InlineData("$\"\\e{x:bad\\q}\"")]
    [InlineData("\"\\e\"u8value")]
    public void Invalid_spellings_remain_errors(string expression)
    {
        using var parsed = Parse(expression, "CSharp13");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Theory]
    [InlineData("\"\\\\e\"")]
    [InlineData("@\"\\e\"")]
    [InlineData("$@\"\\e{x:\\e}\"")]
    [InlineData("\"\"\"\\e\"\"\"")]
    [InlineData("$\"\"\"\\e{x}\\e\"\"\"")]
    [InlineData("$\"plain {x,5:X} and {x}\"")]
    public void Literal_backslashes_and_ordinary_interpolation_keep_the_old_tree(string expression)
    {
        using var prior = Parse(expression, "CSharp12");
        using var current = Parse(expression, "CSharp13");
        Assert.True(prior.Accepted);
        Assert.True(current.Accepted);
        Assert.Equal(SyntaxDumper.Dump(prior.Tree), SyntaxDumper.Dump(current.Tree));
    }

    [Fact]
    public void The_core_and_companions_are_independently_composable()
    {
        string source = Source("\"\\e\"");
        string escapedUtf8 = Source("\"\\e\"u8");
        string interpolation = Source("$\"{x:a\\e}\"");
        var builder = CSharp12Composition.CreateBuilder();
        var core = builder.Add(EscapeSequenceModule.Instance).Build();
        using var plainResult = core.Parse(source, CSharp12Composition.Start);
        using var coreUtf8 = core.Parse(escapedUtf8, CSharp12Composition.Start);
        using var coreInterpolation = core.Parse(interpolation, CSharp12Composition.Start);
        Assert.True(plainResult.Success && !plainResult.HasErrors);
        Assert.True(!coreUtf8.Success || coreUtf8.HasErrors);
        Assert.True(!coreInterpolation.Success || coreInterpolation.HasErrors);

        var full = builder.Add(EscapeUtf8StringsModule.Instance).Add(EscapeInterpolatedStringsModule.Instance).Build();
        using var fullUtf8 = full.Parse(escapedUtf8, CSharp12Composition.Start);
        using var fullInterpolation = full.Parse(interpolation, CSharp12Composition.Start);
        Assert.True(fullUtf8.Success && !fullUtf8.HasErrors);
        Assert.True(fullInterpolation.Success && !fullInterpolation.HasErrors);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp13").Profile);
        Assert.Contains("csharp13.esc-escape-sequence", profile.Features);
        Assert.Contains("csharp13.esc-interpolated-strings", profile.Features);
        Assert.Contains("csharp13.esc-utf8-strings", profile.Features);
        Assert.DoesNotContain("csharp-13.0.esc-escape-sequence", profile.MissingFeatures);
    }

    [Fact]
    public void Changing_interpolation_text_switches_views_during_reparse()
    {
        string before = Source("$\"{x}plain\"") + " class D {}";
        string after = Source("$\"{x}\\e\"") + " class D {}";
        var request = new ParseRequest(after, "CSharp13", "escape.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        Assert.True(original.Accepted);
        Assert.True(changed.Accepted);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.Single(Enumerable.Range(0, original.Tree.NodeCount),
            node => InterpolatedRegularStringExpression.Is(original.Tree, node));
        Assert.Single(Enumerable.Range(0, changed.Tree.NodeCount),
            node => EscapeInterpolatedStringExpression.Is(changed.Tree, node));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string expression, string profile) =>
        CSharpParser.Parse(new(Source(expression), profile, "escape.cs", []));

    private static string Source(string expression) => $"class C {{ void M(int x) {{ var v = {expression}; }} }}";
}
