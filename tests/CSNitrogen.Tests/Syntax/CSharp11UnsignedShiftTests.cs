using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11UnsignedShiftTests
{
    [Theory]
    [InlineData("class C { int M(int x, int n) => x >>> n; }")]
    [InlineData("class C { void M(int x, int n) { x >>>= n; } }")]
    [InlineData("struct S { public static S operator >>>(S x, int n) => x; }")]
    [InlineData("struct S { public static S operator >>>(S x, S n) => x; }")]
    public void Unsigned_shift_forms_start_at_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(Environment.NewLine, current.Issues));
    }

    [Theory]
    [InlineData("class C { int M(int a, int b) => a >> > b; }")]
    [InlineData("class C { int M(int a, int b) => a > /*gap*/ >> b; }")]
    [InlineData("class C { int M(int a, int b) => a >>> = b; }")]
    [InlineData("class C { int M(int a, int b) => a >>>> b; }")]
    [InlineData("class C { void M(int a, int b) { a >>> b; } }")]
    [InlineData("class C { int M(int a, int b) => a + b >>>= 1; }")]
    [InlineData("class C { int M(int a, int b) => (a, b) >>>= 1; }")]
    [InlineData("class C { int M(object a) => a as C >>> 1; }")]
    [InlineData("struct S { public static S operator >>>=(S x, int n) => x; }")]
    public void Malformed_shift_tokens_and_invalid_source_local_shapes_are_rejected(string source)
    {
        using var current = Parse(source, "CSharp11");
        Assert.False(current.Accepted);
    }

    [Theory]
    [InlineData("class C { T F<T>() => default; object M() => F<C<C<int>>>(); } class C<T> {}")]
    [InlineData("class C { T F<T>() => default; int M() => F<C<C<int>>>() >>> 1; } class C<T> {}")]
    [InlineData("class C { int M(int x, int y) => x >> y; void N(int x, int y) { x >>= y; } }")]
    [InlineData("class C { bool M(int x) => x is > 8 >>> 1; }")]
    [InlineData("class C { int M(int x, int y) => x >>> -y; }")]
    [InlineData("class C { int M(int x, int y) => x >>> /*gap*/ y; }")]
    public void Unsigned_shift_composes_with_existing_source_forms(string source)
    {
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(Environment.NewLine, current.Issues));
    }

    [Fact]
    public void A_named_constant_pattern_contains_the_shift()
    {
        using var document = Parse("class C { const int K = 8; bool M(int x) => x is K >>> 1; }", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        var tree = document.Tree;
        var test = IsConstantPatternExpressionExpression.Create(tree, FindNode(document, "IsConstantPatternExpression"));
        Assert.True(UnsignedRightShiftExpressionExpression.Is(tree, test.Pattern.Index));
        Assert.Equal("K >>> 1", tree.GetText(test.Pattern.Index).ToString());
    }

    [Fact]
    public void The_typed_binary_operator_groups_with_other_shifts_and_arithmetic()
    {
        using var document = Parse("class C { int M(int a, int b, int c) => a + 1 >>> b >> c; }", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        var tree = document.Tree;
        var signed = ShiftRightExpressionExpression.Create(tree, FindNode(document, "ShiftRightExpression"));
        var shift = UnsignedRightShiftExpressionExpression.Create(tree, signed.Left.Index);
        Assert.True(AddExpressionExpression.Is(tree, shift.Left.Index));
        Assert.Equal(">>>", tree.GetText(shift.Operator.Index).ToString());
        Assert.Equal("b", tree.GetText(shift.Right.Index).ToString());
        Assert.Equal("a + 1 >>> b", tree.GetText(shift.Index).ToString());
        Assert.Equal("c", tree.GetText(signed.Right.Index).ToString());
    }

    [Fact]
    public void The_typed_compound_assignment_is_right_associative()
    {
        using var document = Parse("class C { void M(int a, int b) { a >>>= b >>>= 1; } }", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        var tree = document.Tree;
        var outer = UnsignedRightShiftAssignmentExpressionExpression.Create(tree,
            FindNode(document, "UnsignedRightShiftAssignmentExpression", "a >>>= b >>>= 1"));
        var inner = UnsignedRightShiftAssignmentExpressionExpression.Create(tree, outer.Value.Index);
        Assert.Equal(">>>=", tree.GetText(outer.Operator.Index).ToString());
        Assert.Equal(">>>=", tree.GetText(inner.Operator.Index).ToString());
        Assert.Equal("b", tree.GetText(inner.Target.Index).ToString());
    }

    [Fact]
    public void An_overload_preserves_the_operator_declaration_and_token_span()
    {
        using var document = Parse("struct S { public static S operator >>>(S x, int n) => x; }", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        var declaration = OperatorDeclarationNode.Create(document.Tree, FindNode(document, "OperatorDeclaration"));
        Nitrogen.Token op = declaration.Operator;
        Assert.Equal(">>>", document.Tree.GetText(op.Index).ToString());
    }

    [Fact]
    public void The_module_can_be_selected_independently_for_a_custom_composition()
    {
        const string source = "struct S { public static S operator >>>(S left, int right) => left; int M(int x) { x >>>= 1; return x >>> 2; } }";
        var builder = CSharp10Composition.CreateBuilder();
        using var before = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!before.Success || before.HasErrors);
        using var after = builder.Add(UnsignedRightShiftModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(after.Success && !after.HasErrors);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.Contains("csharp11.unsigned-right-shift", profile.Features);
        Assert.DoesNotContain("csharp-11.0.unsigned-right-shift-operator", profile.MissingFeatures);
    }

    private static int FindNode(ParseDocument document, string kind, string? text = null) =>
        Assert.Single(Enumerable.Range(0, document.Tree.NodeCount), index =>
            document.Tree.Language!.GetKindName(document.Tree.Kind(index)) == kind &&
            (text is null || document.Tree.GetText(index).SequenceEqual(text)));

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "shift.cs", []));
}
