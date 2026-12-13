using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp15CollectionExpressionArgumentTests
{
    [Fact]
    public void Typed_collection_keeps_the_argument_clause_and_element_tail()
    {
        const string expression = "[with /* gap */ (capacity: 3), 1, ..items,]";
        using var document = Parse(expression);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var collection = CollectionExpressionWithArgumentsExpression.Create(tree,
            Assert.Single(Nodes(tree, CollectionExpressionWithArgumentsExpression.Is)));
        Assert.Equal(expression, tree.GetText(collection.Index).ToString());
        Assert.Equal("with", tree.GetText(collection.ArgumentClause.Keyword.Index).ToString());
        Assert.Equal("(capacity: 3)", tree.GetText(collection.ArgumentClause.Arguments.Index).ToString());
        var tail = collection.Tail.Value;
        Assert.Equal(",", tree.GetText(tail.Comma.Index).ToString());
        Assert.Equal(2, tail.Elements.Value.Items.Count);
        Assert.Equal(",", tree.GetText(tail.Elements.Value.TrailingComma.Value.Index).ToString());
    }

    [Theory]
    [InlineData("[with()]")]
    [InlineData("[with(),]")]
    [InlineData("[with(ref item, out existing)]")]
    [InlineData("[with([with(1), 2]), ..with(3)]")]
    [InlineData("condition ? [with(1)] : [with(2), 3]")]
    [InlineData("value switch { 0 => [with(1)], _ => [with(2)] }")]
    public void Accepts_argument_clauses_in_collection_positions(string expression)
    {
        using var document = Parse(expression);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.NotEmpty(Nodes(document.Tree, CollectionExpressionWithArgumentsExpression.Is));
    }

    [Theory]
    [InlineData("[1, with(2)]")]
    [InlineData("[with(1), with(2)]")]
    [InlineData("[with(1) + 2]")]
    [InlineData("[with(1).M()]")]
    [InlineData("[with(1),,]")]
    [InlineData("[with(,)]")]
    public void Rejects_malformed_or_misplaced_argument_clauses(string expression)
    {
        using var document = Parse(expression);
        Assert.False(document.Accepted);
        Assert.NotEmpty(document.Issues);
    }

    [Theory]
    [InlineData("[@with(1)]")]
    [InlineData("[(with(1))]")]
    [InlineData("[..with(1)]")]
    [InlineData("[with<int>(1)]")]
    [InlineData(@"[w\u0069th(1)]")]
    public void Other_with_invocations_keep_their_ordinary_shape(string expression)
    {
        using var document = Parse(expression);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.Empty(Nodes(document.Tree, CollectionExpressionWithArgumentsExpression.Is));
        Assert.Single(Nodes(document.Tree, InvocationExpressionExpression.Is));
    }

    [Fact]
    public void Earlier_CSharp_profile_interprets_the_same_text_as_an_invocation()
    {
        const string expression = "[with(1), 2]";
        using var earlier = Parse(expression, "CSharp14");
        using var current = Parse(expression);
        Assert.True(earlier.Accepted, string.Join(" | ", earlier.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Single(Nodes(earlier.Tree, InvocationExpressionExpression.Is));
        Assert.Empty(Nodes(current.Tree, InvocationExpressionExpression.Is));
        Assert.Single(Nodes(current.Tree, CollectionExpressionWithArgumentsExpression.Is));
    }

    [Fact]
    public void CSharp15_exposes_the_capability_and_reports_pending_syntax()
    {
        var earlier = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        var current = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp15").Profile);
        Assert.Equal(new Version(15, 0), current.Version);
        Assert.False(current.Complete);
        Assert.Equal(new[] { "Grammars/CollectionExpressionArguments.ngr" },
            current.Grammars.Except(earlier.Grammars, StringComparer.Ordinal));
        Assert.Contains("csharp15.collection-expression-arguments", current.Features);
        Assert.DoesNotContain("csharp-15.0.collection-expression-arguments", current.MissingFeatures);
        Assert.Equal(new[]
        {
            "csharp-15.0.closed-hierarchies", "csharp-15.0.extension-indexers",
            "csharp-15.0.labeled-break-and-continue", "csharp-15.0.union-types"
        }, current.MissingFeatures);
        var incomplete = ProfileResolver.ResolveCustom("incomplete", ["csharp15.collection-expression-arguments"]);
        Assert.Null(incomplete.Profile);
        Assert.Equal(2, incomplete.Issues.Count(issue => issue.Code == "missing-requirement"));
    }

    private static ParseDocument Parse(string expression, string profile = "CSharp15") =>
        CSharpParser.Parse(new("class C { object M() => " + expression + "; }", profile, "collections.cs", []));

    private static IEnumerable<int> Nodes(SyntaxTree tree, Func<SyntaxTree, int, bool> predicate) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => predicate(tree, node));
}
