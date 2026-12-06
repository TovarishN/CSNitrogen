using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11ListPatternTests
{
    [Theory]
    [InlineData("class C { bool M(int[] x) => x is []; }")]
    [InlineData("class C { bool M(int[] x) => x is [1, > 2,]; }")]
    [InlineData("class C { bool M(int[] x) => x is [1, .., 2]; }")]
    [InlineData("class C { bool M(int[] x) => x is [1, .. var tail] all && all.Length == tail.Length + 1; }")]
    [InlineData("class C { bool M(int[][] x) => x is [[1, ..], [.., 2]]; }")]
    [InlineData("class C { bool M(int[] x) => x is [.. [1, 2]]; }")]
    [InlineData("class C { bool M(object[] x) => x is [string]; }")]
    [InlineData("class C { bool M(int[] x) => x is not ([]) and ([1, ..] or [2]); }")]
    [InlineData("class C { bool M((int[], int[]) x) => x is ([1], [2, ..]); }")]
    [InlineData("class C { int[] Items; bool M(C x) => x is { Items: [.., 1] }; }")]
    [InlineData("class C { int M(int[] x) => x switch { [1, ..] when x.Length > 1 => 1, [] => 0, _ => -1 }; }")]
    [InlineData("class C { int M(int[] x) { switch (x) { case [1] all when all.Length > 0: return 1; default: return 0; } } }")]
    public void List_patterns_compose_from_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(Environment.NewLine, current.Issues));
    }

    [Theory]
    [InlineData("class C { bool M(int[] x) => x is [.., ..]; }")]
    [InlineData("class C { bool M(int[] x) => x is ..; }")]
    [InlineData("class C { bool M(int[] x) => x is [not ..]; }")]
    [InlineData("class C { bool M(int[] x) => x is [(..)]; }")]
    [InlineData("class C { bool M(int[] x) => x is { Length: .. }; }")]
    [InlineData("class C { int M(int[] x) => x switch { .. => 1, _ => 0 }; }")]
    [InlineData("class C { bool M(int[] x) => x is [1,,2]; }")]
    [InlineData("class C { bool M(int[] x) => x is [,]; }")]
    [InlineData("class C { bool M(object[] x) => x is [(.. as object)]; }")]
    [InlineData("class C { bool M(object[] x) => x is [(.. == null)]; }")]
    [InlineData("class C { bool M(object[] x) => x is ((.. as object)); }")]
    [InlineData("class C { void M(int[] x) { switch (x) { case .. as object: break; } } }")]
    [InlineData("class C { void M(int[] x) { switch (x) { case not .. as object: break; } } }")]
    public void Invalid_list_or_slice_patterns_are_rejected(string source)
    {
        using var current = Parse(source, "CSharp11");
        Assert.False(current.Accepted);
    }

    [Fact]
    public void Range_expressions_keep_their_expression_context()
    {
        const string source = "class C { int[] M(int[] x) => x[1..]; System.Range N() => ..; }";
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(Environment.NewLine, current.Issues));
    }

    [Theory]
    [InlineData("[(1..)]")]
    [InlineData("[checked((..).Start)]")]
    [InlineData("[1 + (..).Start]")]
    public void Real_range_expressions_in_pattern_operands_remain_available(string pattern)
    {
        using var document = Parse($"class C {{ bool M(object[] x) => x is {pattern}; }}", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
    }

    [Fact]
    public void The_typed_tree_exposes_items_slice_operand_trailing_comma_and_designation()
    {
        const string pattern = "[1, .. var tail,] all";
        using var document = Parse($"class C {{ bool M(int[] x) => x is {pattern}; }}", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        var tree = document.Tree;
        int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => ListPatternNode.Is(tree, n));
        var list = ListPatternNode.Create(tree, index);
        Assert.Equal(pattern, tree.GetText(index).ToString());
        Assert.True(list.Designation.HasValue);
        Assert.Equal("all", tree.GetText(list.Designation.Value.Index).ToString());
        Assert.True(list.Elements.HasValue);
        var elements = list.Elements.Value;
        Assert.Equal(2, elements.Items.Count);
        Assert.True(elements.TrailingComma.HasValue);
        var slice = SlicePatternNode.Create(tree, elements.Items[1].Index);
        Assert.Equal("..", tree.GetText(slice.Operator.Index).ToString());
        Assert.True(slice.Pattern.HasValue);
        Assert.Equal("var tail", tree.GetText(slice.Pattern.Value.Index).ToString());
    }

    [Fact]
    public void Duplicate_slice_diagnostic_points_to_the_second_slice()
    {
        const string source = "class C { bool M(int[] x) => x is [.., ..]; }";
        using var document = Parse(source, "CSharp11");
        var issue = Assert.Single(document.Issues, issue => issue.Code == "CSN2075");
        Assert.Equal(source.LastIndexOf("..", StringComparison.Ordinal), issue.Span.Start);
    }

    [Fact]
    public void The_module_can_be_selected_independently_for_a_custom_composition()
    {
        const string source = "class C { bool M(int[] x) => x is [1, ..] or []; }";
        var builder = CSharp10Composition.CreateBuilder();
        using var before = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!before.Success || before.HasErrors);
        using var after = builder.Add(ListPatternsModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(after.Success && !after.HasErrors);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.Contains("csharp11.list-patterns", profile.Features);
        Assert.DoesNotContain("csharp-11.0.list-patterns", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "list-pattern.cs", []));
}
