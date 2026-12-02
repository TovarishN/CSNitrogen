using CSNitrogen.Parsing;
using CSNitrogen.Preprocessing;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8VerbatimInterpolationTests
{
    [Theory]
    [InlineData("""@$"plain text {{brace}} ""quote"" backslash\\" """)]
    [InlineData("""@$"{x,5:N2} between {x + 1}." """)]
    [InlineData("@$\"{x\n+1}\"")]
    [InlineData("""@$"{ "#if" }" """)]
    [InlineData("""@$"{(global::System.Math.Abs(x)):#0} /* not a comment */" """)]
    [InlineData("""$"outer {@$"{ "#endif" }"}" """)]
    [InlineData("""@$"{(x > 0 ? x : -x)}".Length""")]
    public void Alternate_prefix_starts_in_csharp8(string expression)
    {
        string source = $"class C {{ object M(int x) => {expression}; }}";
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source);
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("@$")]
    [InlineData("$@")]
    public void A_multiline_verbatim_interpolation_does_not_create_directives(string prefix)
    {
        string source = "class C { string M(int x) => " + prefix +
            "\"head\n#if literal\n{x /* } */ :#0}\n#endif\nlast\"; }\n#if true\nclass After {}\n#endif";
        using var parsed = Parse(source);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(new[] { "if", "endif" }, parsed.Directives.Select(d => d.Kind));
        Assert.Contains("#if literal", parsed.MaskedText);
        Assert.Contains("class After", parsed.MaskedText);
    }

    [Fact]
    public void Incremental_preprocessing_agrees_on_edits_inside_multiline_verbatim_text()
    {
        const string before = "class C { string M(int x) => @$\"head\ntext\n{x}\nend\"; }\n#if true\nclass After {}\n#endif";
        string after = before.Replace("text", "#if literal", StringComparison.Ordinal);
        var previous = ConditionalPreprocessor.Process(new(before, new(8, 0), []));
        var request = new PreprocessRequest(after, new(8, 0), []);
        var fresh = ConditionalPreprocessor.Process(request);
        var reparsed = ConditionalPreprocessor.Reprocess(previous, request, [TextChange.Between(before, after)], out bool spliced);
        Assert.False(spliced);
        Assert.False(fresh.HasErrors);
        Assert.Equal(fresh.MaskedText, reparsed.MaskedText);
        Assert.Equal(fresh.Directives.ToArray(), reparsed.Directives.ToArray());
        Assert.Contains("#if literal", reparsed.MaskedText);
    }

    [Fact]
    public void The_existing_conditional_colon_check_applies_to_the_new_prefix()
    {
        using var parsed = Parse("""class C { string M(bool t) => @$"{t ? 1 : 0}"; }""");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2062");
    }

    [Fact]
    public void The_alternate_node_keeps_verbatim_spans_and_typed_holes()
    {
        const string expression = """@$"a {x,5:#0} b {x + 1} c" """;
        using var parsed = Parse("class C { string M(int x) => " + expression + "; }", "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => AlternateInterpolatedVerbatimStringExpression.Is(tree, n));
        var interpolation = AlternateInterpolatedVerbatimStringExpression.Create(tree, node);
        Assert.Equal(expression.TrimEnd(), tree.GetText(node).ToString());
        Assert.Equal("@$\"a {", tree.GetText(interpolation.Open.Index).ToString());
        Assert.Equal(2, interpolation.Holes.Count);
        Assert.Equal("x", tree.GetText(interpolation.Holes[0].Expression.Index).ToString());
        Assert.Equal(",5", tree.GetText(interpolation.Holes[0].Width.Value.Index).ToString());
        Assert.Equal(":#0", tree.GetText(interpolation.Holes[0].Format.Value.Index).ToString());
    }

    [Fact]
    public void The_alternate_prefix_module_is_independently_selectable()
    {
        const string source = """class C { string M(int x) => @$"{x}"; }""";
        var baseline = CSharp6Composition.CreateBuilder().Build();
        var extended = CSharp6Composition.CreateBuilder().Add(AlternateVerbatimInterpolationModule.Instance).Build();
        using var prior = baseline.Parse(source, CSharp6Composition.Start);
        using var current = extended.Parse(source, CSharp6Composition.Start);
        Assert.False(prior.Success);
        Assert.True(current.Success && !current.HasErrors);
    }

    [Theory]
    [InlineData("""@ $"text" """, false)]
    [InlineData("""@$ "{x}" """, false)]
    [InlineData("""@$"{x}" """, true)]
    public void The_prefix_is_contiguous(string expression, bool accepted)
    {
        using var parsed = Parse("class C { string M(int x) => " + expression + "; }");
        Assert.Equal(accepted, parsed.Accepted);
    }

    [Theory]
    [InlineData("$\"value {x +\n 1}\"")]
    [InlineData("$\"{x /*\ncomment*/ + 1}\"")]
    [InlineData("$\"{@\"a\nb\"}\"")]
    public void The_regular_multiline_hole_boundary_remains_csharp11(string expression)
    {
        string source = $"class C {{ string M(int x) => {expression}; }}";
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp11");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    private static ParseDocument Parse(string source, string profile = "CSharp8") =>
        CSharpParser.Parse(new(source, profile, "verbatim-interpolation.cs", []));
}
