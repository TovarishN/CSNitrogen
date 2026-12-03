using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8RangeTests
{
    [Theory]
    [InlineData("^1", "IndexFromEndExpression")]
    [InlineData("a..b", "RangeExpression")]
    [InlineData("a..", "RangeFromExpression")]
    [InlineData("..b", "RangeToExpression")]
    [InlineData("..", "UnboundedRangeExpression")]
    [InlineData("a[^1..^2]", "ElementExpression")]
    [InlineData("F<int>..N", "RangeExpression")]
    [InlineData("0..2", "RangeExpression")]
    [InlineData("a/*start*/../*end*/^b", "RangeExpression")]
    public void Index_and_range_forms_start_in_csharp8(string expression, string kind)
    {
        using var prior = Parse(expression, "CSharp7_3");
        Assert.False(prior.Accepted);
        using var current = Parse(expression, "CSharp8");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Contains(Nodes(current, expression), node => Kind(current, node) == kind);
    }

    [Theory]
    [InlineData("a * b..c + d", "AddExpression", "RangeExpression", "b..c")]
    [InlineData("a..b * c", "MultiplyExpression", "RangeExpression", "a..b")]
    [InlineData("a..b.Member", "RangeExpression", "MemberExpression", "b.Member")]
    [InlineData("(a..b).Start", "MemberExpression", "RangeExpression", "a..b")]
    [InlineData("^a..^b", "RangeExpression", "IndexFromEndExpression", "^a")]
    [InlineData("a..+b", "RangeExpression", "UnaryExpression", "+b")]
    [InlineData("a.. * b", "RangeExpression", "PointerIndirectionExpression", "* b")]
    [InlineData("(Index)^1", "BitXorExpression", "ParenthesizedExpression", "(Index)")]
    [InlineData("(int)^1", "CastExpression", "IndexFromEndExpression", "^1")]
    [InlineData("(Index)..1", "RangeExpression", "ParenthesizedExpression", "(Index)")]
    [InlineData("a..(b..c)", "RangeExpression", "ParenthesizedExpression", "(b..c)")]
    [InlineData("a..b?.P", "RangeExpression", "NullConditionalAccess", "b?.P")]
    [InlineData("(a..)?.P", "NullConditionalAccess", "ParenthesizedExpression", "(a..)")]
    [InlineData("(a as object)..b", "RangeExpression", "ParenthesizedExpression", "(a as object)")]
    [InlineData("a ^= b", "AssignmentExpression", "NameExpression", "b")]
    public void Operators_bind_at_the_expected_precedence(string expression, string root, string nested, string text)
    {
        using var parsed = Parse(expression, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Nodes(parsed, expression), node => Kind(parsed, node) == root);
        Assert.Contains(Nodes(parsed, text), node => Kind(parsed, node) == nested);
    }

    [Theory]
    [InlineData("a..b..c")]
    [InlineData("..a..b")]
    [InlineData("a....b")]
    [InlineData("0...2")]
    [InlineData("...2")]
    [InlineData("a. .b")]
    [InlineData("a..^")]
    [InlineData("a..=b")]
    [InlineData("^..a")]
    [InlineData("-..a")]
    [InlineData("(int)..a")]
    [InlineData("a as object..b")]
    [InlineData("a as object..")]
    [InlineData("a..?.P")]
    [InlineData("a..?[0]")]
    [InlineData("a.. b => b")]
    [InlineData("a.. from x in y select x")]
    [InlineData("^a => b")]
    [InlineData("^from x in y select x")]
    public void Invalid_range_and_index_syntax_is_rejected(string expression)
    {
        using var parsed = Parse(expression, "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void Range_and_index_views_keep_operator_and_operand_spans()
    {
        const string expression = "^a..^b";
        using var parsed = Parse(expression, "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int rangeNode = Assert.Single(Nodes(parsed, expression), node => RangeExpressionExpression.Is(tree, node));
        var range = RangeExpressionExpression.Create(tree, rangeNode);
        Assert.Equal("..", tree.GetText(range.Operator.Index).ToString());
        var start = IndexFromEndExpressionExpression.Create(tree, range.Start.Index);
        var end = IndexFromEndExpressionExpression.Create(tree, range.End.Index);
        Assert.Equal("^", tree.GetText(start.Operator.Index).ToString());
        Assert.Equal("^", tree.GetText(end.Operator.Index).ToString());
        Assert.Equal("a", tree.GetText(start.Value.Index).ToString());
        Assert.Equal("b", tree.GetText(end.Value.Index).ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void The_modules_can_be_selected_independently(bool indexes, bool ranges)
    {
        var builder = CSharp1SafeComposition.CreateBuilder();
        if (indexes) builder.Add(IndexFromEndModule.Instance);
        if (ranges) builder.Add(RangeExpressionsModule.Instance);
        var language = builder.Build();
        using var index = language.Parse("class C { int M() { return ^1; } }", CSharp1SafeComposition.Start);
        using var range = language.Parse("class C { int M() { return 1..2; } }", CSharp1SafeComposition.Start);
        using var combined = language.Parse("class C { int M() { return ^1..^2; } }", CSharp1SafeComposition.Start);
        Assert.Equal(indexes, index.Success && !index.HasErrors);
        Assert.Equal(ranges, range.Success && !range.HasErrors);
        Assert.Equal(indexes && ranges, combined.Success && !combined.HasErrors);
    }

    [Fact]
    public void The_named_profile_reports_range_and_index_support()
    {
        const string feature = "csharp-8.0.ranges-and-indexes";
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp8").Profile);
        Assert.Contains(feature, profile.RequestedFeatures);
        Assert.DoesNotContain(feature, profile.MissingFeatures);
    }

    private static IEnumerable<int> Nodes(ParseDocument parsed, string text) =>
        Enumerable.Range(0, parsed.Tree.NodeCount)
            .Where(node => parsed.Tree.GetText(node).SequenceEqual(text));

    private static string Kind(ParseDocument parsed, int node) =>
        parsed.Tree.Language!.GetKindName(parsed.Tree.Kind(node));

    private static ParseDocument Parse(string expression, string profile) =>
        CSharpParser.Parse(new($"unsafe class C {{ object M() => {expression}; }}", profile, "ranges.cs", []));
}
