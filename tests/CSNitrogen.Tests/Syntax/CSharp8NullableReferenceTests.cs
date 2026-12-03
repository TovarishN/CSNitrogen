using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8NullableReferenceTests
{
    [Theory]
    [InlineData("class C { string? s; object? M(object? o) => o; }")]
    [InlineData("class C { string?[]?[]? s; int[]? n; }")]
    [InlineData("class C { bool M(object o) => o is string[]?[] s; }")]
    [InlineData("class C { bool M(object o) => o is (int,int)[]?[]; }")]
    [InlineData("class C { System.Collections.Generic.List<string?[]?> field; }")]
    [InlineData("class C { object M(object o) => (string?[]?)o; }")]
    [InlineData("class C { object M() => new string?[1]; }")]
    [InlineData("class C { object M() => new string[]?[1]; }")]
    [InlineData("class C { object M() => new string[]?[] { null }; }")]
    [InlineData("class C { object M() => new string[]?[] { null }[0]; }")]
    [InlineData("class C { object M() => new string[]?[1] { null }[0]; }")]
    [InlineData("class C { void M(params string[]? a) {} void N(int i, params string[]?[] b) {} }")]
    [InlineData("struct S { public S(params string[]? values) {} }")]
    [InlineData("class C { object M() => new string[]?[] { null }?[0]; }")]
    [InlineData("unsafe class C { int M() => sizeof(string?) + sizeof(string[]?); }")]
    [InlineData("class C { object M() => typeof(string?[]); }")]
    [InlineData("class C<T> where T : class /* gap */ ?,new() {}")]
    [InlineData("class B {} class C<T> where T : B? {}")]
    [InlineData("class C { object M(object o) => o!; }")]
    [InlineData("class C { bool M(object o) => o! != null; }")]
    [InlineData("class C { int? M(string x) => x?.Trim()!.Length; }")]
    [InlineData("class C { static string M<T>() => null!; System.Func<string> N() => M<int>!; }")]
    public void Nullable_reference_forms_are_accepted_by_csharp8(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp8");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        using var latest = Parse(source, "CSharp14");
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("class C { object M(object o) => o!!; }")]
    [InlineData("class C { object M(object o) => (o!)!; }")]
    [InlineData("class C { object M() => new string[]? { null }; }")]
    [InlineData("class C { object M() => new string[]?[1]?[0]; }")]
    [InlineData("class C { static C(params string[]? values) {} }")]
    [InlineData("class C { bool M(object o) => o is string[]? s; }")]
    [InlineData("class C { bool M(object o) => o is null!; }")]
    [InlineData("class C { const int N = 2; bool M(int x) => x is N!; }")]
    [InlineData("class C { object M(object o) => o! = null; }")]
    [InlineData("class C { object[]? ? field; }")]
    [InlineData("class C { object M() => typeof(string[]?); }")]
    [InlineData("class C { object M() => typeof(string?); }")]
    [InlineData("class C : object? {}")]
    [InlineData("class C : string[]? {}")]
    [InlineData("class C<T> where T : class?,notnull {}")]
    [InlineData("class C<T> where T : new(),class? {}")]
    [InlineData("class C<T> where T : int? {}")]
    [InlineData("class C<T> where T : int[]? {}")]
    public void Invalid_nullable_forms_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("o is string[] ? a : b")]
    [InlineData("o is string ? a : b")]
    [InlineData("o as string[]?[] ? a : b")]
    public void A_conditional_question_mark_remains_an_expression_operator(string expression)
    {
        using var parsed = Parse($"class C {{ object M(object o, object a, object b) => {expression}; }}", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => ConditionalExpressionExpression.Is(tree, node));
    }

    [Fact]
    public void An_existing_nullable_value_array_keeps_its_type_operator_payload()
    {
        const string source = "class C { int M(object value) => value is int?[] ? 1 : 0; }";
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        foreach (var parsed in new[] { prior, current })
        {
            var tree = parsed.Tree;
            int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
                n => IsExpressionExpression.Is(tree, n));
            int type = IsExpressionExpression.Create(tree, node).Type.Value.Index;
            Assert.True(TypeSyntaxTypeReference.Is(tree, type));
            Assert.Equal("int?[]", tree.GetText(type).ToString());
        }
    }

    [Theory]
    [InlineData("N! + 1")]
    [InlineData("C.N! + 1")]
    public void Null_suppression_can_continue_a_constant_pattern_expression(string constant)
    {
        using var parsed = Parse($"class C {{ const int N = 2; bool M(int x) => x is {constant}; }}", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => IsConstantPatternExpressionExpression.Is(tree, n));
        var pattern = IsConstantPatternExpressionExpression.Create(tree, node).Pattern;
        Assert.Equal(constant, tree.GetText(pattern.Index).ToString());
        Assert.True(AddExpressionExpression.Is(tree, pattern.Index));
    }

    [Fact]
    public void Nullable_array_ranks_and_suppression_have_typed_spans()
    {
        const string source = "class C { string?[]?[,] Field; object M(object o) => o!; }";
        using var parsed = Parse(source, "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        var type = AnnotatedArrayTypeNode.Create(tree,
            Assert.Single(nodes, n => AnnotatedArrayTypeNode.Is(tree, n)));
        Assert.Equal("string?", tree.GetText(type.Element.Index).ToString());
        Assert.Equal("[]", tree.GetText(type.First.Rank.Index).ToString());
        Assert.Equal("?", tree.GetText(type.First.Mark.Index).ToString());
        Assert.Equal("[,]", tree.GetText(type.Rest[0].Index).ToString());
        var suppression = NullForgivingExpressionExpression.Create(tree,
            Assert.Single(nodes, n => NullForgivingExpressionExpression.Is(tree, n)));
        Assert.Equal("o", tree.GetText(suppression.Value.Index).ToString());
        Assert.Equal("!", tree.GetText(suppression.Operator.Index).ToString());
    }

    [Fact]
    public void Notnull_becomes_a_constraint_without_renaming_prior_identifiers()
    {
        const string source = "class C<T> where T : notnull {}";
        using var prior = Parse(source, "CSharp7_3");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        using var current = Parse(source, "CSharp8");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        var tree = current.Tree;
        Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => NotNullConstraintConstraintExtension.Is(tree, n));
        using var escaped = Parse("class notnull {} class C<T> where T : @notnull {}", "CSharp8");
        Assert.True(escaped.Accepted, string.Join(" | ", escaped.Issues));
        Assert.DoesNotContain(Enumerable.Range(0, escaped.Tree.NodeCount),
            n => NotNullConstraintConstraintExtension.Is(escaped.Tree, n));
    }

    [Theory]
    [InlineData("class C { string?[]? F; }", "type")]
    [InlineData("class C<T> where T : class? {}", "constraint")]
    [InlineData("class C { object M(object o) {return o!;} }", "suppression")]
    public void Nullable_syntax_modules_are_independently_selectable(string source, string capability)
    {
        var baseline = CSharp2Composition.CreateBuilder().Build();
        var builder = CSharp2Composition.CreateBuilder();
        if (capability == "type") builder.Add(NullableReferenceTypesModule.Instance);
        if (capability == "constraint") builder.Add(NullableReferenceConstraintsModule.Instance);
        if (capability == "suppression") builder.Add(NullForgivingModule.Instance);
        using var prior = baseline.Parse(source, CSharp2Composition.Start);
        using var current = builder.Build().Parse(source, CSharp2Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
    }

    [Fact]
    public void The_named_profile_reports_nullable_reference_syntax()
    {
        const string feature = "csharp-8.0.nullable-reference-types";
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp8").Profile);
        Assert.Contains(feature, profile.RequestedFeatures);
        Assert.DoesNotContain(feature, profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "nullable.cs", []));
}
