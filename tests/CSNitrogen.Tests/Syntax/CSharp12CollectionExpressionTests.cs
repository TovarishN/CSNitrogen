using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp12CollectionExpressionTests
{
    [Fact]
    public void Typed_collection_preserves_the_spread_and_trailing_comma()
    {
        const string expression = "[1, ..items,]";
        const string source = "class C { object M() => " + expression + "; }";
        using var result = CSharpParser.Parse(new(source, "CSharp12", "collections.cs", []));
        Assert.True(result.Accepted, string.Join(" | ", result.Issues));
        var tree = result.Tree;
        var collection = CollectionExpressionExpression.Create(tree, Assert.Single(Nodes(tree, CollectionExpressionExpression.Is)));
        var spread = SpreadElementNode.Create(tree, Assert.Single(Nodes(tree, SpreadElementNode.Is)));
        Assert.Equal(expression, tree.GetText(collection.Index).ToString());
        Assert.Equal("..", tree.GetText(spread.Operator.Index).ToString());
        Assert.Equal("items", tree.GetText(spread.Value.Index).ToString());
        Assert.Equal(",", tree.GetText(collection.Elements.Value.TrailingComma.Value.Index).ToString());
    }

    [Fact]
    public void A_custom_composition_can_add_the_module_without_changing_csharp11()
    {
        const string source = "class C { object M() => flag ? item?[i] : [1]; }";
        var builder = CSharp11Composition.CreateBuilder();
        using var withoutCollections = builder.Build().Parse(source, CSharp11Composition.Start);
        Assert.True(!withoutCollections.Success || withoutCollections.HasErrors);
        using var withCollections = builder.Add(CollectionExpressionsModule.Instance).Build().Parse(source, CSharp11Composition.Start);
        Assert.True(withCollections.Success && !withCollections.HasErrors);

        var tree = withCollections.Tree;
        var conditional = ConditionalExpressionWithElementAccessExpression.Create(tree,
            Assert.Single(Nodes(tree, ConditionalExpressionWithElementAccessExpression.Is)));
        Assert.Equal("flag", tree.GetText(conditional.Condition.Index).ToString());
        Assert.Equal("item?[i]", tree.GetText(conditional.True.Index).ToString());
        Assert.Equal("[1]", tree.GetText(conditional.False.Value.Index).ToString());

        var older = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        var newer = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp12").Profile);
        Assert.DoesNotContain("csharp12.collection-expressions", older.Features);
        Assert.Contains("csharp12.collection-expressions", newer.Features);
        Assert.DoesNotContain("csharp-12.0.collection-expressions", newer.MissingFeatures);
    }

    [Fact]
    public void An_ordinary_conditional_keeps_its_existing_node_in_both_profiles()
    {
        const string source = "class C { object M() => flag ? (item?[i]) : other; }";
        using var older = CSharpParser.Parse(new(source, "CSharp11", "collections.cs", []));
        using var newer = CSharpParser.Parse(new(source, "CSharp12", "collections.cs", []));
        Assert.True(older.Accepted);
        Assert.True(newer.Accepted);
        Assert.Single(Nodes(older.Tree, ConditionalExpressionExpression.Is));
        var node = Assert.Single(Nodes(newer.Tree, ConditionalExpressionExpression.Is));
        Assert.Empty(Nodes(newer.Tree, ConditionalExpressionWithElementAccessExpression.Is));
        Assert.Equal("(item?[i])", newer.Tree.GetText(ConditionalExpressionExpression.Create(newer.Tree, node).True.Index).ToString());
    }

    [Fact]
    public void The_retry_node_is_specific_to_the_profile_with_collection_expressions()
    {
        const string source = "class C { object M() => flag ? item?[i] : other; }";
        using var older = CSharpParser.Parse(new(source, "CSharp11", "collections.cs", []));
        using var newer = CSharpParser.Parse(new(source, "CSharp12", "collections.cs", []));
        Assert.True(older.Accepted);
        Assert.True(newer.Accepted);
        Assert.Single(Nodes(older.Tree, ConditionalExpressionExpression.Is));
        var node = Assert.Single(Nodes(newer.Tree, ConditionalExpressionWithElementAccessExpression.Is));
        Assert.Equal("item?[i]", newer.Tree.GetText(
            ConditionalExpressionWithElementAccessExpression.Create(newer.Tree, node).True.Index).ToString());
    }

    private static IEnumerable<int> Nodes(SyntaxTree tree, Func<SyntaxTree, int, bool> predicate) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => predicate(tree, node));
}
