using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9TypePatternObservationTests
{
    [Theory]
    [InlineData("class C { int M(object x) { switch (x) { case int: return 1; default: return 0; } } }", "int")]
    [InlineData("class C { int M(object x, bool ok) => x switch { string when ok => 1, _ => 0 }; }", "string")]
    [InlineData("class C { int M(object x) => x switch { global::C => 1, _ => 0 }; }", "global::C")]
    [InlineData("class C { int M(object x) { switch (x) { case global::C: return 1; default: return 0; } } }", "global::C")]
    [InlineData("class C { int M(object x) => x switch { C[] => 1, _ => 0 }; }", "C[]")]
    [InlineData("class C { int M(object x) => x switch { System.Collections.Generic.List<int> => 1, _ => 0 }; }", "System.Collections.Generic.List<int>")]
    [InlineData("class C<T> { int M(object x) { switch (x) { case C<int>: return 1; default: return 0; } } }", "C<int>")]
    [InlineData("class C { int M(object x) => x switch { (int, int)[] => 1, _ => 0 }; }", "(int, int)[]")]
    [InlineData("class C { object P; bool M(C x) => x is { P: int }; }", "int")]
    [InlineData("class C { bool M((object, object) x) => x is (int, null); }", "int")]
    public void Definite_type_patterns_compile_from_csharp9(string source, string type)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var pattern = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<TypePatternSyntax>());
        Assert.Equal(type, pattern.Type.ToString());
    }

    [Fact]
    public void Ordinary_terminal_names_can_represent_types_or_constants_after_binding()
    {
        const string source = "class C { const int K = 1; int M(object x) => x switch { global::C.K => 1, C => 2, _ => 0 }; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var patterns = current.Tree.GetRoot().DescendantNodes().OfType<ConstantPatternSyntax>();
        Assert.Collection(patterns, p => Assert.Equal("global::C.K", p.Expression.ToString()), p => Assert.Equal("C", p.Expression.ToString()));
    }
}
