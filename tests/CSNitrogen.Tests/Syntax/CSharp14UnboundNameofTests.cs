using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14UnboundNameofTests
{
    [Theory]
    [InlineData("nameof(A<>)", "A:1")]
    [InlineData("nameof(A < /* omitted */ >)", "A:1")]
    [InlineData("nameof(System.Collections.Generic.Dictionary<,>)", "Dictionary:2")]
    [InlineData("nameof(global::N.A<>.P)", "A:1")]
    [InlineData("nameof(global::A<int>.B<>)", "B:1")]
    [InlineData("nameof(A<>.B<int>)", "A:1")]
    [InlineData("nameof(A<>.B<,>.Q)", "A:1 B:2")]
    [InlineData("nameof(A<,,>.P.ToString)", "A:3")]
    [InlineData("nameof(A<>).Length", "A:1")]
    public void The_new_expression_preserves_omitted_arity_and_is_versioned(string expression, string expected)
    {
        using var older = Parse(expression, "CSharp13");
        Assert.False(older.Accepted);
        Assert.Empty(Nodes(older.Tree, "UnboundNameofExpression"));

        using var document = Parse(expression);
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var tree = document.Tree;
        int index = Assert.Single(Nodes(tree, "UnboundNameofExpression"));
        var nameofNode = UnboundNameofExpressionExpression.Create(tree, index);
        Assert.Equal("nameof", tree.GetText(nameofNode.Keyword.Index).ToString());
        Assert.NotEmpty(tree.GetText(nameofNode.Entity.Index).ToString());
        Assert.Equal(expected, string.Join(" ", OmittedArity(tree)));
        Assert.Empty(Nodes(tree, "NameofInvocation"));
    }

    [Theory]
    [InlineData("nameof(A<int>)", "NameofExpression")]
    [InlineData("nameof(A.B)", "NameofInvocation")]
    [InlineData("@nameof(1)", "InvocationExpression")]
    [InlineData("typeof(A<>)", "UnboundTypeOfExpression")]
    public void Existing_expression_trees_are_identical_across_profiles(string expression, string existingKind)
    {
        using var older = Parse(expression, "CSharp13");
        using var current = Parse(expression);
        Assert.True(older.Accepted, string.Join("\n", older.Issues));
        Assert.True(current.Accepted, string.Join("\n", current.Issues));
        Assert.Single(Nodes(current.Tree, existingKind));
        Assert.Empty(Nodes(current.Tree, "UnboundNameofExpression"));
        Assert.Equal(SyntaxDumper.Dump(older.Tree), SyntaxDumper.Dump(current.Tree));
    }

    [Theory]
    [InlineData("nameof(global::A<>)")]
    [InlineData("nameof(global::A<>.P)")]
    [InlineData("nameof(A<B<>>)")]
    [InlineData("nameof(A<int,>)")]
    [InlineData("nameof(A<>[])")]
    [InlineData("nameof((A<>))")]
    [InlineData("nameof(A<>?.P)")]
    [InlineData("@nameof(A<>)")]
    [InlineData("name\\u006Ff(A<>)")]
    [InlineData("F(A<>.P)")]
    [InlineData("A<>.P")]
    public void Omitted_arguments_do_not_leak_into_other_syntax(string expression)
    {
        using var document = Parse(expression);
        Assert.False(document.Accepted);
        Assert.Contains(document.Issues, issue => issue.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Incremental_edit_replaces_a_bound_name_and_retains_the_other_use()
    {
        var request = new ParseRequest("class C { string M() => nameof(A<int>) + nameof(B<int>); }", "CSharp14", "test.cs", []);
        var edited = request with { Source = request.Source.Replace("A<int>", "A<>", StringComparison.Ordinal) };
        using var older = CSharpParser.ParseIncremental(request);
        using var incremental = CSharpParser.Reparse(older, edited, [TextChange.Between(request.Source, edited.Source)]);
        using var full = CSharpParser.Parse(edited);
        Assert.True(older.Accepted);
        Assert.True(incremental.Accepted, string.Join("\n", incremental.Issues));
        Assert.Equal(SyntaxDumper.Dump(full.Tree), SyntaxDumper.Dump(incremental.Tree));
        Assert.Single(Nodes(incremental.Tree, "UnboundNameofExpression"));
        Assert.Single(Nodes(incremental.Tree, "NameofExpression"));
    }

    private static ParseDocument Parse(string expression, string profile = "CSharp14") =>
        CSharpParser.Parse(new($"class C {{ object M() => {expression}; }}", profile, "test.cs", []));

    private static IEnumerable<int> Nodes(SyntaxTree tree, string kind) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => tree.Language!.GetKindName(tree.Kind(node)) == kind);

    private static IEnumerable<string> OmittedArity(SyntaxTree tree) =>
        Nodes(tree, "UnboundPart").Select(node =>
        {
            var part = UnboundPartNode.Create(tree, node);
            return $"{tree.GetText(part.Name.Index).ToString()}:{part.Commas.Count + 1}";
        });
}
