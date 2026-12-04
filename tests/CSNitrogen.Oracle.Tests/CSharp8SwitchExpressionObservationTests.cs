using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8SwitchExpressionObservationTests
{
    [Theory]
    [InlineData("class C { int M(int x) => x switch { 0 => 1, _ => 2, }; }")]
    [InlineData("class C { int M(int x) => x switch {}; }")]
    [InlineData("class C { const int N = 0; int M(int x) => x switch { (N) => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool a, bool b) => x switch { 0 when a && (b) => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool b) => x switch { 0 when (b ? true : false) => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool b) => x switch { 0 when x switch { _ => b } => 1, _ => 2 }; }")]
    [InlineData("class C { int M(object x) => x switch { string { Length: var n } text when n > 0 => n, _ => 0 }; }")]
    [InlineData("class C { int M(int x, int y) => (x,y) switch { (0,0) => 1, var (a,b) when a != b => 2, _ => 3 }; }")]
    [InlineData("class C { object M(object x) => x switch { null => throw new System.Exception(), _ => x }; }")]
    [InlineData("class C { System.Func<int,int> M(int x) => x switch { _ => y => y }; }")]
    [InlineData("class C { int M(int x) => x switch { _ => 1 } switch { _ => 2 }; }")]
    [InlineData("class C { int M(string x) => x switch { nameof(C) + \"x\" => 1, _ => 0 }; }")]
    [InlineData("class C { const int N = 1, M = 2; int Match(int x) => x switch { N * M + 1 => 1, _ => 0 }; }")]
    public void Switch_expressions_compile_from_csharp8(string source)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes(), n => n is SwitchExpressionSyntax);
    }

    [Theory]
    [InlineData("class C { int M(object x) => x is string switch { _ => 1 }; }")]
    [InlineData("class C { int M(object x) => x as string switch { _ => 1 }; }")]
    [InlineData("class C { System.Range M(int x) => x switch { _ => 1 }..0; }")]
    public void Roslyn_recovers_from_a_direct_precedence_mismatch_as_a_warning(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.Contains(current.SyntaxDiagnostics, d => d.Id == "CS8848" && d.Severity == DiagnosticSeverity.Warning);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void An_arm_arrow_does_not_consume_a_nested_lambda()
    {
        const string source = "class C { bool Test(System.Func<int,bool> f) => f(0); " +
            "int M(int x, bool b) => x switch { 0 when Test(n => n == 0) && b => 1, _ => 2 }; }";
        var observed = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(observed.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var node = Assert.Single(observed.Tree.GetRoot().DescendantNodes().OfType<SwitchExpressionSyntax>());
        var first = node.Arms[0];
        var guard = Assert.IsType<BinaryExpressionSyntax>(first.WhenClause!.Condition);
        Assert.Single(guard.DescendantNodes().OfType<LambdaExpressionSyntax>());
        Assert.Equal("=>", first.EqualsGreaterThanToken.Text);
        Assert.Equal("1", first.Expression.ToString());
    }
}
