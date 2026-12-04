using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9TargetTypedNewObservationTests
{
    [Theory]
    [InlineData("class C { int P; C(int a, int b) {} C M(int a, int b) => new(a, b) { P = 1 }; }")]
    [InlineData("class C { void M() { throw new(); } }")]
    [InlineData("class C { (int, int) M() => new(1, 2); }")]
    [InlineData("class C { System.Collections.Generic.List<int> M() => new() { 1, 2, }; }")]
    public void Bindable_creation_compiles_starting_in_csharp9(string source)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>());
    }

    [Theory]
    [InlineData("class C { void M() { var x = new(); } }")]
    [InlineData("class C { void M() { new(); } }")]
    public void Missing_target_requires_a_compilation_diagnostic(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS8754");
        Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>());
    }

    [Theory]
    [InlineData("new(a, b) ?? other", true)]
    [InlineData("new(a, b)?.P", false)]
    [InlineData("new(a, b) ? a : b", false)]
    public void Only_coalescing_preserves_implicit_creation_with_tuple_shaped_arguments(string expression, bool implicitCreation)
    {
        var current = Oracle.Observe($"class C {{ C M(C a, C b, C other) => {expression}; }}", LanguageVersion.CSharp9);
        var nodes = current.Tree.GetRoot().DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>();
        if (implicitCreation)
        {
            Assert.Single(nodes);
            Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        }
        else
        {
            Assert.Empty(nodes);
            Assert.Contains(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        }
    }

    [Fact]
    public void Explicit_tuple_array_is_not_implicit_creation()
    {
        const string source = "class A {} class B {} class C { object M() => new (A, B)[1]; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<ArrayCreationExpressionSyntax>());
        Assert.Empty(current.Tree.GetRoot().DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>());
    }
}
