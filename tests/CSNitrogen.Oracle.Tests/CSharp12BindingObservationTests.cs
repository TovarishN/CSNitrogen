using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nitrogen;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp12BindingObservationTests
{
    private const string Buffer = "[System.Runtime.CompilerServices.InlineArray(4)] struct Buffer { int element; }";

    [Theory]
    [InlineData(Buffer + " class C { static int M(Buffer b) => b[0]; }")]
    [InlineData(Buffer + " class C { static int M(Buffer b) => b[1..3][0]; }")]
    [InlineData("struct C { public string P; public static string M() => nameof(P.Length); }")]
    [InlineData("[A(nameof(P.Length))] class C { public string P; } class A : System.Attribute { public A(string name) {} }")]
    public void Binding_enforces_the_version_for_source_with_identical_syntax(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp11);
        var after = Oracle.Observe(source, LanguageVersion.CSharp12);
        Assert.Empty(before.SyntaxDiagnostics);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.True(before.Tree.GetRoot().IsEquivalentTo(after.Tree.GetRoot()));
        Assert.Contains(before.CompilationDiagnostics,
            item => item.Id == "CS9058" && item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        Assert.DoesNotContain(after.CompilationDiagnostics, item => item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        AssertSameSyntax(source);
    }

    [Theory]
    [InlineData(Buffer + " class C { static int M(Buffer b) => b[4]; }", "CS9166")]
    [InlineData("[System.Runtime.CompilerServices.InlineArray(0)] struct Buffer { int element; }", "CS9167")]
    [InlineData("struct C { public string P; public static int M() => P.Length; }", "CS0120")]
    public void Compiler_checks_bounds_attribute_arguments_and_evaluated_receivers(string source, string diagnostic)
    {
        var observed = Oracle.Observe(source, LanguageVersion.CSharp12);
        Assert.Empty(observed.SyntaxDiagnostics);
        Assert.Contains(observed.CompilationDiagnostics,
            item => item.Id == diagnostic && item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        AssertSameSyntax(source);
    }

    private static void AssertSameSyntax(string source)
    {
        using var prior = CSharpParser.Parse(new(source, "CSharp11", "binding.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp12", "binding.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(SyntaxDumper.Dump(prior.Tree), SyntaxDumper.Dump(current.Tree));
    }
}
