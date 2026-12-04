using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9InitAccessorObservationTests
{
    [Theory]
    [InlineData("class C { public int P { get; init; } }")]
    [InlineData("class C { int x; int this[int i] { get => x; init => x = value; } }")]
    [InlineData("interface I { int P { init; } }")]
    [InlineData("abstract class C { public abstract int P { init; } }")]
    [InlineData("struct S { public readonly int P { get; init; } }")]
    [InlineData("readonly struct S { public int P { get; init; } }")]
    public void Init_requires_csharp9(string source)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<AccessorDeclarationSyntax>(),
            a => a.IsKind(SyntaxKind.InitAccessorDeclaration));
    }

    [Theory]
    [InlineData("class C { int P { get; set; init; } }", "CS1007")]
    [InlineData("class C { static int P { get; init; } }", "CS8856")]
    [InlineData("struct S { int P { get => 1; readonly init {} } }", "CS8903")]
    [InlineData("class C { int f; ref int P { get => ref f; init {} } }", "CS8147")]
    [InlineData("class C { int P { init; } }", "CS8051")]
    [InlineData("class C { int P { get; @init; } }", "CS1014")]
    [InlineData("class C { int P { get; \\u0069nit; } }", "CS1014")]
    [InlineData("class C { int this[int i] { get; init; } }", "CS0501")]
    [InlineData("interface I { int this[int i] { get => 0; init; } }", "CS0501")]
    [InlineData("interface I { int P { get; init {} } }", "CS0525")]
    public void Compiler_reports_source_local_accessor_restrictions(string source, string diagnostic)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp9).CompilationDiagnostics,
            d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("class C { int P { get; init {} } }")]
    [InlineData("class C { int P { get => 0; init; } }")]
    public void Csharp14_allows_a_field_backed_accessor_in_a_property_with_an_accessor_body(string source)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp13).CompilationDiagnostics, d => d.Id == "CS9260");
        var current = Oracle.Observe(source, LanguageVersion.CSharp14);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Assignment_legality_depends_on_binding()
    {
        const string source = "class C { public int P { get; init; } void M(C c) { c.P = 1; } }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS8852");
    }
}
