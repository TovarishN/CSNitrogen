using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10StructInitializerObservationTests
{
    [Theory]
    [InlineData("struct S { public S() {} }")]
    [InlineData("readonly struct S { readonly int x = 1; public S() {} }")]
    [InlineData("ref struct S { int x = 1; public S() {} }")]
    [InlineData("struct S<T> { int x = 1; public S(int _) {} }")]
    [InlineData("struct S { int P { get; set; } = 1; public S() {} }")]
    [InlineData("struct S { public event System.Action E = delegate {}; public S() {} }")]
    [InlineData("struct S { int x = 1; public S(int _) : this() {} }")]
    [InlineData("partial struct S { int x = 1; } partial struct S { public S(int _) {} }")]
    public void Parameterless_constructors_and_instance_initializers_compile_from_csharp10(string source)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp9);
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes(), node => node is ConstructorDeclarationSyntax);
    }

    [Theory]
    [InlineData("struct S { private S() {} }", "CS8958")]
    [InlineData("struct S { public S() : this() {} }", "CS0516")]
    [InlineData("struct S { public S(int _) : base() {} }", "CS0522")]
    [InlineData("struct S { int x = 1; }", "CS8983")]
    [InlineData("struct S { int P { get; set; } = 1; }", "CS8983")]
    [InlineData("struct S { public event System.Action E = delegate {}; }", "CS8983")]
    [InlineData("struct S { int x = 1; static S() {} }", "CS8983")]
    [InlineData("record struct R { int x = 1; }", "CS8983")]
    [InlineData("record struct R { int P { get; set; } = 1; }", "CS8983")]
    public void Roslyn_enforces_source_local_struct_constructor_restrictions(string source, string diagnostic)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Definite_assignment_remains_a_compiler_check()
    {
        const string source = "struct S { int x = 1; int y; public S() {} }";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp10);
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS0171");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }
}
