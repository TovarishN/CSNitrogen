using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11UnsignedShiftObservationTests
{
    [Theory]
    [InlineData("class C { int M(int x, int n) => x >>> n; }", SyntaxKind.UnsignedRightShiftExpression)]
    [InlineData("class C { void M(int x, int n) { x >>>= n; } }", SyntaxKind.UnsignedRightShiftAssignmentExpression)]
    [InlineData("struct S { public static S operator >>>(S x, int n) => x; }", SyntaxKind.OperatorDeclaration)]
    [InlineData("struct S { public static S operator >>>(S x, S n) => x; }", SyntaxKind.OperatorDeclaration)]
    [InlineData("class C { const int Value = -1 >>> 1; }", SyntaxKind.UnsignedRightShiftExpression)]
    [InlineData("class C { bool M(int x) => x is > 8 >>> 1; }", SyntaxKind.UnsignedRightShiftExpression)]
    public void Roslyn_compiles_the_unsigned_shift_forms_from_csharp11(string source, SyntaxKind kind)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var node = Assert.Single(after.Tree.GetRoot().DescendantNodes(), node => node.IsKind(kind));
        string expected = kind == SyntaxKind.UnsignedRightShiftAssignmentExpression ? ">>>=" : ">>>";
        Assert.Contains(node.DescendantTokens(), token => token.Text == expected);
    }

    [Fact]
    public void A_named_constant_pattern_contains_the_shift()
    {
        var tree = Oracle.Observe("class C { const int K = 8; bool M(int x) => x is K >>> 1; }", LanguageVersion.CSharp11).Tree;
        Assert.Empty(tree.GetDiagnostics());
        var pattern = Assert.Single(tree.GetRoot().DescendantNodes().OfType<ConstantPatternSyntax>());
        Assert.Equal(SyntaxKind.UnsignedRightShiftExpression, pattern.Expression.Kind());
        Assert.Equal("K >>> 1", pattern.Expression.ToString());
    }

    [Fact]
    public void Arithmetic_binds_before_unsigned_shift_and_signed_shift_groups_to_the_left()
    {
        var tree = Oracle.Observe("class C { int M(int a, int b, int c) => a + 1 >>> b >> c; }",
            LanguageVersion.CSharp11).Tree;
        var signed = Assert.Single(tree.GetRoot().DescendantNodes().OfType<BinaryExpressionSyntax>(),
            n => n.IsKind(SyntaxKind.RightShiftExpression));
        var unsigned = Assert.IsAssignableFrom<BinaryExpressionSyntax>(signed.Left);
        Assert.Equal(SyntaxKind.UnsignedRightShiftExpression, unsigned.Kind());
        Assert.Equal(SyntaxKind.AddExpression, unsigned.Left.Kind());
    }

    [Fact]
    public void Nested_generic_closers_are_independent_from_a_following_shift()
    {
        const string source = """
            class Box<T> {}
            class C { int F<T>() => 1; int M() => F<Box<Box<int>>>() >>> 1; }
            """;
        var observed = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(observed.SyntaxDiagnostics);
        Assert.DoesNotContain(observed.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var shift = Assert.Single(observed.Tree.GetRoot().DescendantNodes().OfType<BinaryExpressionSyntax>(),
            node => node.IsKind(SyntaxKind.UnsignedRightShiftExpression));
        var invocation = Assert.IsType<InvocationExpressionSyntax>(shift.Left);
        Assert.Equal("F<Box<Box<int>>>()", invocation.ToString());
    }

    [Theory]
    [InlineData("a >> > b")]
    [InlineData("a > /*gap*/ >> b")]
    [InlineData("a >>> = b")]
    [InlineData("a >>>> b")]
    public void Split_or_overlong_shift_tokens_are_malformed(string expression)
    {
        var observed = Oracle.Observe($"class C {{ int M(int a, int b) => {expression}; }}", LanguageVersion.CSharp11);
        Assert.Contains(observed.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Operand_and_overload_binding_remain_compiler_responsibilities()
    {
        var observed = Oracle.Observe("class C { int M(string x) => x >>> 1; }", LanguageVersion.CSharp11);
        Assert.Empty(observed.SyntaxDiagnostics);
        Assert.Contains(observed.CompilationDiagnostics, d => d.Id == "CS0019");
    }
}
