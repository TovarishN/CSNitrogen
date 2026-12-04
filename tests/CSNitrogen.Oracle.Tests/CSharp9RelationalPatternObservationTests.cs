using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9RelationalPatternObservationTests
{
    [Theory]
    [InlineData("class C { bool M(int x) => x is < -1; }", "< -1")]
    [InlineData("class C { bool M(int x) => x is >= 1 + 2 << 3; }", ">= 1 + 2 << 3")]
    [InlineData("class C { bool M(int x, bool ready) => x is > 1 + 2 && ready; }", "> 1 + 2")]
    [InlineData("class C { bool M(int x, bool ready) => x is > 0 == ready; }", "> 0")]
    [InlineData("class C { int M(int x) => x is < 2 ? 10 : 20; }", "< 2")]
    [InlineData("class C { bool M(int x) => x is < (1 | 2); }", "< (1 | 2)")]
    [InlineData("class C { bool M(int x) => x is <= checked(1 | 2); }", "<= checked(1 | 2)")]
    [InlineData("class C { int M(int x) => x switch { > 2 when x != 3 => 1, _ => 0 }; }", "> 2")]
    [InlineData("class C { int M(int x) { switch (x) { case <= 0: return 1; default: return 0; } } }", "<= 0")]
    [InlineData("class C { int P; bool M(C x) => x is { P: > 0 }; }", "> 0")]
    [InlineData("class C { bool M((int, int) x) => x is (<= 0, 3); }", "<= 0")]
    public void Relational_patterns_compile_from_csharp9(string source, string patternText)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var pattern = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<RelationalPatternSyntax>());
        Assert.Equal(patternText, pattern.ToString());
    }

    [Theory]
    [InlineData("class C { bool M(int x) => x is >= nameof(C).Length; }", "nameof(C).Length")]
    [InlineData("class C { int this[int i] => 0; bool M(int x, C a) => x is < a[i: 1 | 2]; }", "a[i: 1 | 2]")]
    [InlineData("class C { int this[int j, int i] => 0; bool M(int x, C a) => x is < a[1 | 2, i: 3]; }", "a[1 | 2, i: 3]")]
    public void Nonconstant_operands_have_a_binding_diagnostic(string source, string operand)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS9135");
        var pattern = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<RelationalPatternSyntax>());
        Assert.Equal(operand, pattern.Expression.ToString());
    }

    [Fact]
    public void A_bare_query_cannot_be_a_relational_pattern_operand()
    {
        const string source = "class C { bool M(int x, int[] q) => x is < from a in q select a | 1; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(current.SyntaxDiagnostics, d => d.Id == "CS8848");
    }
}
