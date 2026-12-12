using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14ImplicitLambdaModifierTests
{
    [Theory]
    [InlineData("(ref x) => x", "ref", "x", false)]
    [InlineData("(in x) => x", "in", "x", false)]
    [InlineData("(text, out result) => result = 1", "out", "result", false)]
    [InlineData("static (ref readonly x) => x", "ref readonly", "x", false)]
    [InlineData("(scoped ref readonly x) => x", "ref readonly", "x", true)]
    [InlineData("(scoped out x) => x = 1", "out", "x", true)]
    [InlineData("([A] scoped value, y) => y", "", "value", true)]
    [InlineData("[A] int ([A] ref x) => x", "ref", "x", false)]
    [InlineData("(ref scoped) => scoped", "ref", "scoped", false)]
    [InlineData("(@scoped, in @ref) => @ref", "in", "@ref", false)]
    public void Parenthesized_parameters_expose_modifiers_and_authored_names(
        string expression, string mode, string name, bool scoped)
    {
        using var document = Parse(expression);
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var tree = document.Tree;
        var parameter = ModifiedParameters(tree).Single();
        Assert.Equal(name, tree.GetText(parameter.Name.Index).ToString());
        Assert.Equal(scoped, parameter.Scope.HasValue);
        Assert.Equal(mode, parameter.Mode.HasValue ? tree.GetText(parameter.Mode.Value.Index).ToString() : "");
        if (expression.Contains("[A]", StringComparison.Ordinal))
            Assert.Equal(1, parameter.Attributes.Count);
    }

    [Theory]
    [InlineData("(ref x) => x")]
    [InlineData("(x, out y) => y = x")]
    [InlineData("(scoped ref readonly x) => x")]
    [InlineData("([A] in x) => x")]
    public void Earlier_profiles_do_not_select_the_new_signature(string expression)
    {
        using var document = Parse(expression, "CSharp13");
        Assert.False(document.Accepted);
        Assert.Empty(ModifiedParameters(document.Tree));
    }

    [Fact]
    public void Scoped_before_an_inferred_name_is_disambiguated_by_version()
    {
        const string expression = "(scoped x) => x";
        using var older = Parse(expression, "CSharp13");
        Assert.True(older.Accepted);
        Assert.Empty(ModifiedParameters(older.Tree));
        int signature = Assert.Single(Nodes(older.Tree, "LambdaExplicitSignature"));
        SeparatedList<AnonymousParameterNode> parameters = LambdaExplicitSignatureNode.Create(older.Tree, signature).Items;
        Assert.Equal(1, parameters.Count);
        Assert.Equal("scoped", older.Tree.GetText(parameters[0].Type.Index).ToString());
        using var current = Parse(expression);
        Assert.True(current.Accepted);
        Assert.True(ModifiedParameters(current.Tree).Single().Scope.HasValue);
        Assert.Empty(Nodes(current.Tree, "AnonymousParameter"));
    }

    [Theory]
    [InlineData("(int a, ref int x) => x")]
    [InlineData("(ref scoped x, int y) => y")]
    [InlineData("(scoped R x) => x")]
    [InlineData("([A] x, y) => y")]
    [InlineData("(params int[] xs) => xs.Length")]
    [InlineData("(params @scoped xs) => 0")]
    [InlineData("(int x = 1) => x")]
    [InlineData("scoped => scoped")]
    [InlineData("(@scoped, x) => @scoped")]
    public void Existing_lambda_forms_keep_their_signature(string expression)
    {
        using var document = Parse(expression);
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        Assert.Empty(ModifiedParameters(document.Tree));
    }

    [Theory]
    [InlineData("(int x, ref y) => y")]
    [InlineData("(scoped x, ref int y) => y")]
    [InlineData("([A] scoped x, [A] int y) => y")]
    [InlineData("(scoped x, int y = 0) => y")]
    [InlineData("(ref x = 0) => x")]
    [InlineData("(params args) => args")]
    [InlineData("(params scoped args) => args")]
    [InlineData("delegate(ref x) { }")]
    [InlineData("(scoped) => scoped")]
    [InlineData("(scoped, ref x) => scoped")]
    public void Invalid_implicit_signatures_are_rejected(string expression)
    {
        using var document = Parse(expression);
        Assert.False(document.Accepted);
        Assert.Contains(document.Issues, issue => issue.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void An_unparenthesized_lambda_parameter_cannot_have_a_ref_modifier()
    {
        const string source = "class C { object F = ref x => x; }";
        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.False(document.Accepted);
        Assert.Empty(ModifiedParameters(document.Tree));
    }

    [Theory]
    [InlineData("async (ref x) => await F(x)", "ref")]
    [InlineData("static async (in x) => await F(x)", "in")]
    [InlineData("async (out x) => await F(x)", "out")]
    [InlineData("async (scoped x) => await F()", "scoped")]
    [InlineData("async (ref readonly x) => await F()", "ref readonly")]
    public void Async_restrictions_use_the_new_modifier_spans(string expression, string modifier)
    {
        using var document = Parse(expression);
        Assert.False(document.Accepted);
        var issue = Assert.Single(document.Issues, issue => issue.Code == "CSN2052");
        Assert.Equal(modifier, document.OriginalText[issue.Span.Start..issue.Span.End]);
        Assert.Single(Nodes(document.Tree, "AwaitExpression"));
        Assert.Single(ModifiedParameters(document.Tree));
    }

    [Theory]
    [InlineData("(ref field) => field", false)]
    [InlineData("(field, ref x) => field", false)]
    [InlineData("(ref @field) => @field", true)]
    public void The_property_field_keyword_policy_recognizes_new_parameters(string expression, bool accepted)
    {
        using var document = CSharpParser.Parse(new($"class C {{ object P => {expression}; }}", "CSharp14", "test.cs", []));
        Assert.Equal(accepted, document.Accepted);
        if (!accepted)
            Assert.Contains(document.Issues, issue => issue.Message.Contains("escape the name field", StringComparison.Ordinal));
    }

    [Fact]
    public void Incremental_edit_reclassifies_the_lambda_signature()
    {
        var request = new ParseRequest("class C { object M() => (ref int x, int y) => x + y; }", "CSharp14", "test.cs", []);
        var edited = request with { Source = "class C { object M() => (ref x, y) => x + y; }" };
        using var before = CSharpParser.ParseIncremental(request);
        using var incremental = CSharpParser.Reparse(before, edited, [TextChange.Between(request.Source, edited.Source)]);
        using var full = CSharpParser.Parse(edited);
        Assert.True(before.Accepted);
        Assert.True(incremental.Accepted, string.Join("\n", incremental.Issues));
        Assert.Empty(ModifiedParameters(before.Tree));
        Assert.Single(ModifiedParameters(incremental.Tree));
        Assert.Equal(SyntaxDumper.Dump(full.Tree), SyntaxDumper.Dump(incremental.Tree));
    }

    private static ParseDocument Parse(string expression, string profile = "CSharp14") =>
        CSharpParser.Parse(new($"class C {{ object M() => {expression}; }}", profile, "test.cs", []));

    private static IEnumerable<ModifiedImplicitLambdaParameterNode> ModifiedParameters(SyntaxTree tree) =>
        Nodes(tree, "ModifiedImplicitLambdaParameter").Select(node => ModifiedImplicitLambdaParameterNode.Create(tree, node));

    private static IEnumerable<int> Nodes(SyntaxTree tree, string kind) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => tree.Language!.GetKindName(tree.Kind(node)) == kind);
}
