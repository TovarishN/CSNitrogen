using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp7DiscardTests
{
    [Theory]
    [InlineData("CSharp6")]
    [InlineData("CSharp7")]
    public void Bare_underscore_keeps_the_identifier_tree_for_binding(string profile)
    {
        const string source = "class C { void M(){int _=0;_=1;F(out _);} }";
        using var parsed = CSharpParser.Parse(new(source, profile, "discard.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int assignment = Assert.Single(nodes, n => AssignmentExpressionExpression.Is(tree, n));
        var target = AssignmentExpressionExpression.Create(tree, assignment).Target;
        Assert.True(NameExpressionExpression.Is(tree, target.Index));
        Assert.Equal("_", tree.GetText(target.Index).ToString());
        int argument = Assert.Single(nodes, n => ArgumentNode.Is(tree, n));
        var output = ArgumentNode.Create(tree, argument);
        Assert.True(NameExpressionExpression.Is(tree, output.Value.Index));
        Assert.Equal("_", tree.GetText(output.Value.Index).ToString());
    }

    [Fact]
    public void Declaration_discards_are_distinct_from_escaped_underscore_names()
    {
        const string source = "class C { bool M(object o){var (_, @_)=Pair();F(out int _);F(out int @_);return o is int _;} }";
        using var parsed = CSharpParser.Parse(new(source, "CSharp7", "discard.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Single(nodes, n => tree.Language!.GetKindName(tree.Kind(n)) == "DiscardDesignation");
        Assert.Single(nodes, n => tree.Language!.GetKindName(tree.Kind(n)) == "PatternDiscard");
        var designations = nodes.Where(n => ArgumentNode.Is(tree, n))
            .Select(n => tree.GetText(ArgumentNode.Create(tree, n).Value.Index).ToString());
        Assert.Equal(new[] { "_", "@_" }, designations);
    }
}
