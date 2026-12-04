using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8RecursivePatternTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is {}; }")]
    [InlineData("class C { bool M(object x) => x is string { Length: 1, } text; }")]
    [InlineData("class C { bool M(object x) => x is { Child: { Count: var count }, Tag: _ }; }")]
    [InlineData("class C { bool M(object x) => x is P(X: 1) { Z: 2 } p; }")]
    [InlineData("class C { bool M(object x) => x is (1, (2, _)); }")]
    [InlineData("class C { bool M(object x) => x is (X: 1); }")]
    [InlineData("class C { bool M(object x) => x is (1) p; }")]
    [InlineData("class C { bool M(object x) => x is var (a, (_, b)); }")]
    [InlineData("class C { bool M(object x) => x is var (); }")]
    [InlineData("class C { bool M(object x) => x is var (a); }")]
    [InlineData("class C { object M(object x) => x is {} value ? value : null; }")]
    [InlineData("class C { int M(object x) { switch (x) { case { Length: var n } when n > 0: return n; default: return 0; } } }")]
    [InlineData("class C { int M(int a, int b) { switch (a, b) { case (0, 0): return 1; default: return 0; } } }")]
    public void Recursive_forms_start_in_csharp8(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp8");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        using var latest = Parse(source, "CSharp14");
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is { Length 1 }; }")]
    [InlineData("class C { bool M(object x) => x is { 1 }; }")]
    [InlineData("class C { bool M(object x) => x is { Length: }; }")]
    [InlineData("class C { bool M(object x) => x is { Length.X: 1 }; }")]
    [InlineData("class C { bool M(object x) => x is (1, 2,); }")]
    [InlineData("class C { bool M(object x) => x is string? {}; }")]
    [InlineData("class C { bool M(object x) => x is int? (1); }")]
    [InlineData("class C { bool M(object x) => x is (1, default); }")]
    [InlineData("class C { int M(object x) { switch (x) { case { } when: return 1; default: return 0; } } }")]
    [InlineData("class C { int M(int a, int b) { switch (a, b) { default: return 0; default: return 1; } } }")]
    public void Malformed_or_later_pattern_forms_are_rejected(string source)
    {
        using var current = Parse(source, "CSharp8");
        Assert.False(current.Accepted);
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is string s; }")]
    [InlineData("class C { bool M(object x) => x is var y; }")]
    [InlineData("class C { bool M(int x) => x is (1); }")]
    [InlineData("class C { bool M(object x) => x is int ? true : false; }")]
    [InlineData("class C { int M(int x) { switch (x) { case 1 when true: return 1; default: return 0; } } }")]
    [InlineData("class C { int M(int x) { switch (x) { case (1) when true: return 1; default: return 0; } } }")]
    public void Legacy_pattern_nodes_keep_their_shapes(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(Shape(prior), Shape(current));

        static (string Kind, Nitrogen.TextSpan Span)[] Shape(ParseDocument parsed) =>
            Enumerable.Range(0, parsed.Tree.NodeCount)
                .Select(n => (parsed.Tree.Language!.GetKindName(parsed.Tree.Kind(n)), parsed.Tree.Span(n)))
                .ToArray();
    }

    [Fact]
    public void The_recursive_module_can_be_composed_with_csharp7()
    {
        const string source = "class C { bool M(object x) => x is { Child: { Count: var n } }; }";
        var baseline = CSharp7_3Composition.CreateBuilder().Build();
        var extended = CSharp7_3Composition.CreateBuilder().Add(RecursivePatternsModule.Instance).Build();
        using var prior = baseline.Parse(source, CSharp7_3Composition.Start);
        using var current = extended.Parse(source, CSharp7_3Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var tree = current.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int outer = Assert.Single(nodes, n => IsRecursivePatternExpressionExpression.Is(tree, n));
        var test = IsRecursivePatternExpressionExpression.Create(tree, outer);
        var property = PropertyPatternNode.Create(tree, test.Pattern.Index);
        Assert.Equal("x", tree.GetText(test.Value.Index).ToString());
        Assert.True(property.Members.Entries.HasValue);
        var items = property.Members.Entries.Value.Items;
        Assert.Equal(1, items.Count);
        var child = items[0];
        Assert.Equal("Child", tree.GetText(child.Name.Name.Index).ToString());
        Assert.True(PropertyPatternNode.Is(tree, child.Value.Index));
        Assert.Equal("{ Count: var n }", tree.GetText(child.Value.Index).ToString());
    }

    [Fact]
    public void Deep_first_position_nesting_keeps_the_recursive_nodes()
    {
        const int depth = 24;
        string pattern = "(0, 0)";
        for (int i = 1; i < depth; i++) pattern = $"({pattern}, 0)";
        using var parsed = Parse($"class C {{ bool M(object x) => x is {pattern}; }}", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(depth, Enumerable.Range(0, parsed.Tree.NodeCount)
            .Count(node => PositionalPatternNode.Is(parsed.Tree, node)));
    }

    [Fact]
    public void Profile_coverage_distinguishes_recursive_patterns_and_switch_expressions()
    {
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp8").Profile);
        Assert.Contains("csharp8.recursive-patterns", profile.Features);
        Assert.DoesNotContain("csharp-8.0.recursive-patterns", profile.MissingFeatures);
        Assert.Contains("csharp-8.0.switch-expressions", profile.MissingFeatures);
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is { Name:")]
    [InlineData("class C { bool M(object x) => x is P(1,")]
    [InlineData("class C { int M(object x) { switch(x) { case { X: 0 } when")]
    public void Incomplete_recursive_patterns_produce_diagnostics(string source)
    {
        using var current = Parse(source, "CSharp8");
        Assert.False(current.Accepted);
        Assert.NotEmpty(current.Issues);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "recursive-patterns.cs", []));
}
