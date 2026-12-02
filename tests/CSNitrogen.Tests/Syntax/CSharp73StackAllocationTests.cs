using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp73StackAllocationTests
{
    [Theory]
    [InlineData("stackalloc int[2] {1, 2}")]
    [InlineData("stackalloc int[] {1, 2,}")]
    [InlineData("stackalloc[] {1, 2}")]
    [InlineData("stackalloc[2] {1, 2}")]
    public void Braced_initializers_begin_in_csharp73(string expression)
    {
        string source = $"class C {{ void M() {{ System.Span<int> s = {expression}; }} }}";
        using var prior = Parse(source, "CSharp7_2");
        using var current = Parse(source, "CSharp7_3");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("System.Span<int> s = b ? stackalloc int[1] : stackalloc int[2];")]
    [InlineData("System.Span<int> s = default; s = stackalloc int[1];")]
    [InlineData("System.Span<int> s = default; s = b ? stackalloc int[1] : stackalloc int[2];")]
    public void An_allocation_can_be_a_complete_value_or_a_top_level_conditional_arm(string body)
    {
        string source = $"class C {{ void M(bool b) {{ {body} }} }}";
        using var prior = Parse(source, "CSharp7_1");
        using var current = Parse(source, "CSharp7_2");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("N(stackalloc int[] {1});")]
    [InlineData("System.Span<int> s = (stackalloc int[1]);")]
    [InlineData("System.Span<int> s = b ? b ? stackalloc int[1] : default : default;")]
    [InlineData("System.Span<int> s = default; for(s = stackalloc int[1];;) break;")]
    [InlineData("int n = stackalloc int[] {1}[0];")]
    [InlineData("System.Span<int> s = default; s += stackalloc int[1];")]
    [InlineData("System.Span<int> s = default, t = default; s = t = stackalloc int[1];")]
    public void General_expression_placement_begins_in_csharp8(string body)
    {
        string source = $"class C {{ void M(bool b) {{ {body} }} }}";
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("stackalloc int[] {}")]
    [InlineData("stackalloc int[] {{1}}")]
    [InlineData("stackalloc int[a,b] {1,2}")]
    [InlineData("stackalloc int[]")]
    [InlineData("stackalloc[]")]
    public void Braced_initializers_require_a_nonempty_flat_expression_list(string expression)
    {
        string source = $"class C {{ void M() {{ System.Span<int> s = {expression}; }} }}";
        using var current = Parse(source, "CSharp7_3");
        Assert.False(current.Accepted);
    }

    [Theory]
    [InlineData("try {} catch { System.Span<int> s = stackalloc int[1]; }", false)]
    [InlineData("try {} finally { System.Span<int> s = stackalloc int[] {1}; }", false)]
    [InlineData("try {} catch when (N(stackalloc int[1])) {}", false)]
    [InlineData("try {} catch { void N() { System.Span<int> s = stackalloc int[1]; } }", true)]
    public void Handler_restrictions_stop_at_nested_function_boundaries(string body, bool accepted)
    {
        string source = $"class C {{ void M() {{ {body} }} }}";
        using var parsed = Parse(source, "CSharp8");
        Assert.True(parsed.Accepted == accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void The_initializer_has_typed_children_and_preserves_expression_spans()
    {
        const string expression = "stackalloc int[2] {1, x + 1,}";
        using var parsed = Parse("class C { void M() { var b = " + expression + "; } }", "CSharp7_3");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => InitializedStackAllocExpressionExpression.Is(tree, n));
        var allocation = InitializedStackAllocExpressionExpression.Create(tree, node);
        Assert.Equal(expression, tree.GetText(node).ToString());
        Assert.Equal("int", tree.GetText(allocation.Type.Value.Index).ToString());
        Assert.Equal("2", tree.GetText(allocation.Size.Value.Index).ToString());
        Assert.Equal(2, allocation.Initializer.Items.Count);
        Assert.Equal("x + 1", tree.GetText(allocation.Initializer.Items[1].Index).ToString());
    }

    [Fact]
    public void The_initializer_is_independently_selectable()
    {
        const string source = "class C { void M() { var s = stackalloc[] {1, 2}; } }";
        var baseline = CSharp7Composition.CreateBuilder().Build();
        var extended = CSharp7Composition.CreateBuilder().Add(StackAllocationInitializersModule.Instance).Build();
        using var absent = baseline.Parse(source, CSharp7Composition.Start);
        using var present = extended.Parse(source, CSharp7Composition.Start);
        Assert.False(absent.Success);
        Assert.True(present.Success && !present.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "stack-allocation.cs", []));
}
