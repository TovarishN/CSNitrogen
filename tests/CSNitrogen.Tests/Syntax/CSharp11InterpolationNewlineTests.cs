using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11InterpolationNewlineTests
{
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    [InlineData("\u0085")]
    [InlineData("\u2028")]
    [InlineData("\u2029")]
    public void Regular_holes_keep_the_authored_newline(string newline)
    {
        string expression = $"x +{newline} 1";
        string source = "class C { string M(int x) => $\"prefix {" + expression + "}, {x,5:#0} suffix\"; }";
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        var issue = Assert.Single(prior.Issues, issue => issue.Code == "CSN2003");
        Assert.Equal(source.IndexOf(newline, StringComparison.Ordinal), issue.Span.Start);

        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        var tree = current.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => InterpolatedRegularStringExpression.Is(tree, n));
        var interpolated = InterpolatedRegularStringExpression.Create(tree, node);
        Assert.Equal(2, interpolated.Holes.Count);
        Assert.Equal(expression, tree.GetText(interpolated.Holes[0].Expression.Index).ToString());
        Assert.Equal(",5", tree.GetText(interpolated.Holes[1].Width.Value.Index).ToString());
        Assert.Equal(":#0", tree.GetText(interpolated.Holes[1].Format.Value.Index).ToString());
    }

    [Theory]
    [InlineData("$\"{x // }\n + 1}\"")]
    [InlineData("$\"{x,\n5:#0}\"")]
    [InlineData("$\"{@$\"nested\n{x}\"}\"")]
    public void Comments_alignment_and_nested_strings_can_cross_lines_in_regular_holes(string expression)
    {
        string source = $"class C {{ string M(int x) => {expression}; }}";
        using var prior = Parse(source, "CSharp10");
        using var current = Parse(source, "CSharp11");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("$\"head\n{x}\"")]
    [InlineData("$\"{x}tail\n\"")]
    [InlineData("$\"{x:#0\n00}\"")]
    public void Regular_text_and_format_specifiers_still_reject_physical_newlines(string expression)
    {
        using var parsed = Parse($"class C {{ string M(int x) => {expression}; }}", "CSharp11");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void Nested_verbatim_text_does_not_consume_following_directives()
    {
        const string source = "class C { string M(int x) => $\"{@$\"inner\n#if literal\n{x}\"}\"; }\n#if true\nclass After {}\n#endif";
        using var parsed = Parse(source, "CSharp11");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(new[] { "if", "endif" }, parsed.Directives.Select(d => d.Kind));
        Assert.Contains("#if literal", parsed.MaskedText);
        Assert.Contains("class After", parsed.MaskedText);
    }

    [Theory]
    [InlineData("CSharp11")]
    [InlineData("CSharp12")]
    [InlineData("CSharp13")]
    [InlineData("CSharp14")]
    public void Profiles_report_the_newline_policy(string profileName)
    {
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve(profileName).Profile);
        Assert.Contains("csharp11.interpolation-newlines", profile.Features);
        Assert.DoesNotContain("csharp-11.0.newlines-in-interpolations", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "interpolation-newlines.cs", []));
}
