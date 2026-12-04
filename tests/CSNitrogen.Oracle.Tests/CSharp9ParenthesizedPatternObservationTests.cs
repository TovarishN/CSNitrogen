using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9ParenthesizedPatternObservationTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is (int); }", "(int)")]
    [InlineData("class C { bool M(object x) => x is (int i) && i > 0; }", "(int i)")]
    [InlineData("class C { bool M(object x) => x is (>= 1); }", "(>= 1)")]
    [InlineData("class C { bool M(object x) => x is ({}); }", "({})")]
    [InlineData("class C { bool M((int, int) x) => x is ((1, 2)); }", "((1, 2))")]
    [InlineData("class C { int P; bool M(C x) => x is { P: (> 0) }; }", "(> 0)")]
    [InlineData("class C { int M(object x) => x switch { (int) => 1, _ => 0 }; }", "(int)")]
    [InlineData("class C { int M(object x) => x switch { (int i) when i > 0 => 1, _ => 0 }; }", "(int i)")]
    [InlineData("class C { int M(object x) { switch (x) { case (int i) when i > 0: return i; default: return 0; } } }", "(int i)")]
    public void Parenthesized_patterns_compile_from_csharp9(string source, string group)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var pattern = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<ParenthesizedPatternSyntax>());
        Assert.Equal(group, pattern.ToString());
    }

    [Theory]
    [InlineData("class C { bool M(int x) => x is (1 | 2); }", "(1 | 2)")]
    [InlineData("class C { bool M(int x) => x is (int)-1; }", "(int)-1")]
    [InlineData("class C { int M(int x) => x switch { (int)-1 => 1, _ => 0 }; }", "(int)-1")]
    [InlineData("class C { const int One = 1; bool M(int x) => x is (int)One; }", "(int)One")]
    [InlineData("class C { const int One = 1; bool M(int x) => x is ((int)One); }", "((int)One)")]
    [InlineData("class C { const int One = 1; bool M(int x) => x is (int)(One); }", "(int)(One)")]
    [InlineData("class C { const int One = 1; int M(int x) => x switch { (int)One => 1, _ => 0 }; }", "(int)One")]
    [InlineData("class C { const int when = 1; int M(int x) => x switch { (int)when when x > 0 => 1, _ => 0 }; }", "(int)when")]
    [InlineData("class C { const int when = 1; int M(int x) { switch (x) { case (int)when when x > 0: return 1; default: return 0; } } }", "(int)when")]
    public void Parenthesized_constants_and_casts_keep_expression_syntax(string source, string expression)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var constant = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<ConstantPatternSyntax>());
        Assert.Equal(expression, constant.Expression.ToString());
    }

    [Fact]
    public void A_predefined_cast_can_take_the_contextual_name_when_as_its_operand()
    {
        const string source = "class C { int M(object x, bool ok) => x switch { (int) when ok => 1, _ => 0 }; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(current.SyntaxDiagnostics, d => d.Id == "CS1003");
        var cast = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<CastExpressionSyntax>());
        Assert.Equal("when", cast.Expression.ToString());
    }
}
