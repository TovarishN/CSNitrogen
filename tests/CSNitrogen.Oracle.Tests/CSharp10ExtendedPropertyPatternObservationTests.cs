using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10ExtendedPropertyPatternObservationTests
{
    private const string Types = "record Leaf(int B, int C); record Root(Leaf A, int Z); ";

    [Theory]
    [InlineData("x is { A.B: 1 }")]
    [InlineData("x is Root(_, 0) { A.B: 1 }")]
    [InlineData("x is { A.B: > 0, A.B: < 10 }")]
    [InlineData("x switch { { A.B: > 0 } and { A.C: 1 } => true, _ => false }")]
    public void Dotted_property_paths_compile_from_csharp10(string expression)
    {
        string source = Types + $"class C {{ bool M(Root x) => {expression}; }}";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp9);
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes().OfType<ExpressionColonSyntax>(),
            colon => colon.Expression is MemberAccessExpressionSyntax);
    }

    [Theory]
    [InlineData("x is { A..B: 1 }")]
    [InlineData("x is { A?.B: 1 }")]
    [InlineData("x is { A.B(): 1 }")]
    [InlineData("x is { A[0].B: 1 }")]
    [InlineData("x is { A<T>.B: 1 }")]
    [InlineData("x is { A::B: 1 }")]
    [InlineData("x is { not.B: 1 }")]
    [InlineData("x is { _.B: 1 }")]
    [InlineData("x is Root(A.B: 1, Z: 2)")]
    public void Roslyn_rejects_unsupported_path_shapes_and_positional_labels(string expression)
    {
        string source = Types + $"class C {{ bool M(Root x) => {expression}; }}";
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("@not.B")]
    [InlineData("@_.B")]
    [InlineData("n\\u006ft.B")]
    [InlineData("\\u005f.B")]
    [InlineData("A.not")]
    [InlineData("A._")]
    public void Escaped_contextual_heads_and_contextual_tail_names_compile(string path)
    {
        string source = "record Leaf(int B, int @not, int _); record Root(Leaf A, Leaf @not, Leaf _); " +
            $"class C {{ bool M(Root x) => x is {{ {path}: 1 }}; }}";
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes().OfType<ExpressionColonSyntax>(),
            colon => colon.Expression is MemberAccessExpressionSyntax);
    }

    [Fact]
    public void Resolving_each_member_requires_binding()
    {
        const string source = Types + "class C { bool M(Root x) => x is { A.Missing: 1 }; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }
}
