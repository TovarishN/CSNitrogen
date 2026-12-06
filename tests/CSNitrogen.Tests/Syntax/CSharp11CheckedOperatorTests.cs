using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11CheckedOperatorTests
{
    [Theory]
    [InlineData("struct S { public static S operator checked +(S x, S y) => y; }")]
    [InlineData("struct S { public static S operator checked -(S x, S y) => x; }")]
    [InlineData("struct S { public static S operator checked -(S x) { return x; } }")]
    [InlineData("struct S { public static S operator checked *(S x, S y) => x; }")]
    [InlineData("struct S { public static S operator checked /(S x, S y) => x; }")]
    [InlineData("struct S { public static S operator checked++(S x) => x; }")]
    [InlineData("struct S { public static S operator checked --(S x) => x; }")]
    [InlineData("struct S { public static explicit operator checked int(S x) => 2; }")]
    [InlineData("struct S { public static explicit operator checked S(int x) { return default; } }")]
    [InlineData("struct S { public static S operator checked +(in S x, in S y) => y; }")]
    [InlineData("struct S { public static S operator checked +(S x, S y = default) => y; }")]
    [InlineData("struct S { public static extern S operator checked +(S x, S y); }")]
    [InlineData("interface I { public static I operator checked +(I x,I y) => y; }")]
    [InlineData("struct S { public static System.Collections.Generic.IEnumerable<int> operator checked +(S x, S y) { yield return 1; } }")]
    [InlineData("interface I { static I operator checked +(I x,I y) => y; }")]
    public void Checked_declaration_forms_start_at_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(Environment.NewLine, current.Issues));
    }

    [Theory]
    [InlineData("struct S { public static S operator checked +(S x) => x; }")]
    [InlineData("struct S { public static S operator checked ~ (S x) => x; }")]
    [InlineData("struct S { public static S operator checked >>> (S x, int n) => x; }")]
    [InlineData("struct S { public static S operator checked ++ (S x, S y) => x; }")]
    [InlineData("struct S { public static S operator checked + (params S[] x) => default; }")]
    [InlineData("struct S { public static S operator checked + (ref S x, S y) => x; }")]
    [InlineData("struct S { public static S operator checked + (S x, out S y) { y=x; return x; } }")]
    [InlineData("struct S { private static S operator checked +(S x,S y) => x; }")]
    [InlineData("struct S { public S operator checked +(S x,S y) => x; }")]
    [InlineData("struct S { public static S operator checked +(S x,S y); }")]
    [InlineData("struct S { public static extern S operator checked +(S x,S y) => x; }")]
    [InlineData("struct S { public static explicit operator checked int() => 2; }")]
    [InlineData("struct S { public static explicit operator checked int(S x, S y) => 2; }")]
    [InlineData("struct S { public static implicit operator checked int(S x) => 2; }")]
    [InlineData("struct S { public static S operator unchecked -(S x) => x; }")]
    [InlineData("struct S { public static S operator ch\\u0065cked -(S x) => x; }")]
    [InlineData("struct S { public static S operator checked +(S x,S y) { return ref x; } }")]
    [InlineData("interface I { public static explicit operator checked int(I x) => 2; }")]
    [InlineData("interface I { new public static I operator checked +(I x,I y) => y; }")]
    [InlineData("interface I { public new static I operator checked +(I x,I y) => y; }")]
    [InlineData("interface I { public static async I operator checked +(I x,I y) => y; }")]
    public void Invalid_checked_declarations_are_rejected(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.False(document.Accepted);
    }

    [Fact]
    public void Checked_operators_alone_do_not_enable_static_interface_contracts()
    {
        const string source = "interface I<T> where T : I<T> { static abstract T operator checked +(T x,T y); }";
        var builder = CSharp10Composition.CreateBuilder().Add(CheckedOperatorsModule.Instance);
        using var parsed = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(parsed.Success && !parsed.HasErrors);
        Assert.Contains(CSharpSyntaxPolicy.Check(parsed.Tree, new Version(11, 0)),
            issue => issue.Severity == Nitrogen.DiagnosticSeverity.Error);
    }

    [Fact]
    public void Checked_and_unchecked_expressions_still_use_the_expression_grammar()
    {
        using var document = Parse("class C { int M(int x) => checked(x+1) + unchecked(x+2); }", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
    }

    [Fact]
    public void The_checked_keyword_and_operator_have_distinct_typed_spans()
    {
        const string source = """
            struct S
            {
                public static S operator +(S x, S y) => x;
                public static S operator checked /*keep*/ +(S x, S y) => y;
                public static explicit operator checked int(S x) => 2;
            }
            """;
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        var tree = document.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int ordinary = Assert.Single(nodes, n => OperatorDeclarationNode.Is(tree, n));
        Nitrogen.Token ordinaryToken = OperatorDeclarationNode.Create(tree, ordinary).Operator;
        Assert.Equal("+", tree.GetText(ordinaryToken.Index).ToString());
        int op = Assert.Single(nodes, n => CheckedOperatorDeclarationNode.Is(tree, n));
        var checkedOperator = CheckedOperatorDeclarationNode.Create(tree, op);
        Assert.Equal("checked", tree.GetText(checkedOperator.Checked.Index).ToString());
        Assert.Equal("+", tree.GetText(checkedOperator.Operator.Index).ToString());
        int conversion = Assert.Single(nodes, n => CheckedConversionDeclarationNode.Is(tree, n));
        var checkedConversion = CheckedConversionDeclarationNode.Create(tree, conversion);
        Assert.Equal("explicit", tree.GetText(checkedConversion.Mode.Index).ToString());
        Assert.Equal("checked", tree.GetText(checkedConversion.Checked.Index).ToString());
        Assert.Equal("int", tree.GetText(checkedConversion.Type.Index).ToString());
    }

    [Fact]
    public void The_checked_operator_module_is_independently_selectable()
    {
        const string source = "struct S { public static S operator checked +(S x, S y) => y; }";
        var builder = CSharp10Composition.CreateBuilder();
        using var before = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!before.Success || before.HasErrors);
        using var after = builder.Add(CheckedOperatorsModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(after.Success && !after.HasErrors);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.Contains("csharp11.checked-operators", profile.Features);
        Assert.DoesNotContain("csharp-11.0.checked-user-defined-operators", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "checked-operators.cs", []));
}
