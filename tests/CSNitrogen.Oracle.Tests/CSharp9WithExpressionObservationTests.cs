using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9WithExpressionObservationTests
{
    [Theory]
    [InlineData("r with {}")]
    [InlineData("r with { X = 1, Y = 2, }")]
    [InlineData("r with { X = 1 } with { Y = 2 }")]
    [InlineData("r switch { _ => r } with { X = 1 }")]
    [InlineData("r with { X = 1 } switch { _ => r }")]
    public void Record_copy_expressions_compile_from_csharp9(string expression)
    {
        string source = $"record R(int X, int Y) {{ R M(R r) => {expression}; }}";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8);
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes(), node => node is WithExpressionSyntax);
    }

    [Theory]
    [InlineData("r with { X = { X = 1 } }")]
    [InlineData("r with { [1] = 2 }")]
    [InlineData("r with { X.Y = 1 }")]
    [InlineData("r with { 1 }")]
    [InlineData("r with {}.X")]
    [InlineData("r with {}?.X")]
    [InlineData("r with {}!")]
    public void Invalid_with_syntax_or_initializer_forms_report_a_compiler_error(string expression)
    {
        string source = $"record R(int X) {{ object M(R r) => {expression}; }}";
        var observed = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(observed.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("((object)r) as R with {}", SyntaxKind.WithExpression)]
    [InlineData("r with {} ..2", SyntaxKind.RangeExpression)]
    [InlineData("r with {} ..", SyntaxKind.RangeExpression)]
    public void Precedence_warnings_preserve_accepted_syntax(string expression, SyntaxKind kind)
    {
        string source = $"record R {{ public static implicit operator System.Index(R r) => 0; object M(R r) => {expression}; }}";
        var observed = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(observed.SyntaxDiagnostics, d => d.Id == "CS8848" && d.Severity == DiagnosticSeverity.Warning);
        Assert.DoesNotContain(observed.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(observed.Tree.GetRoot().DescendantNodes().OfType<ArrowExpressionClauseSyntax>(),
            clause => clause.Expression.IsKind(kind) && clause.Expression.ToString() == expression);
    }

    [Theory]
    [InlineData("struct S { public int X; } class C { S M(S s) => s with { X = 1 }; }")]
    [InlineData("class C { object M() { var x = new { X = 0 }; return x with { X = 1 }; } }")]
    public void Struct_and_anonymous_receivers_require_csharp10_binding(string source)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp9);
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.DoesNotContain(prior.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }
}
