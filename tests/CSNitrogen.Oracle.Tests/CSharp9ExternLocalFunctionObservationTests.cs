using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9ExternLocalFunctionObservationTests
{
    [Theory]
    [InlineData("static extern void F();")]
    [InlineData("extern static T F<T>(T value) where T : class;")]
    [InlineData("static extern ref int F();")]
    [InlineData("unsafe extern static int* F(int* x);")]
    [InlineData("unsafe extern async static System.Threading.Tasks.Task F();")]
    [InlineData("[System.Runtime.InteropServices.DllImport(\"sample\")] static extern int F();")]
    public void External_local_functions_compile_from_csharp9(string declaration)
    {
        string source = $"class C {{ void M() {{ {declaration} }} }}";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var local = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<LocalFunctionStatementSyntax>());
        Assert.Contains(local.Modifiers, modifier => modifier.IsKind(SyntaxKind.ExternKeyword));
        Assert.Contains(local.Modifiers, modifier => modifier.IsKind(SyntaxKind.StaticKeyword));
        Assert.True(local.SemicolonToken.IsKind(SyntaxKind.SemicolonToken));
    }

    [Theory]
    [InlineData("extern void F();", "CS8112")]
    [InlineData("static void F();", "CS8112")]
    [InlineData("static extern void F() {}", "CS0179")]
    [InlineData("static extern async System.Threading.Tasks.Task F(int await);", "CS4003")]
    [InlineData("static extern async System.Threading.Tasks.Task F(ref int x);", "CS1988")]
    [InlineData("static unsafe extern async System.Threading.Tasks.Task F(int* x);", "CS4005")]
    public void Roslyn_enforces_declaration_and_async_signature_restrictions(string declaration, string error)
    {
        string source = $"class C {{ void M() {{ {declaration} }} }}";
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp9).CompilationDiagnostics, d => d.Id == error);
    }

    [Fact]
    public void Async_spelling_can_name_a_synchronous_return_type()
    {
        const string source = "class async {} class C { void M() { static extern async F(int await); } }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var local = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<LocalFunctionStatementSyntax>());
        Assert.DoesNotContain(local.Modifiers, modifier => modifier.IsKind(SyntaxKind.AsyncKeyword));
        Assert.Equal("async", local.ReturnType.ToString());
    }

    [Fact]
    public void External_parameters_do_not_inherit_the_enclosing_iterator_restrictions()
    {
        const string source = "class C { System.Collections.Generic.IEnumerable<int> M() { " +
            "static extern void F(in int a, ref int b, out int c); yield return 1; } }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Async_return_type_requires_binding()
    {
        const string source = "class C { void M() { static extern async int F(); } }";
        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "extern-async.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp9).CompilationDiagnostics, d => d.Id == "CS1983");
    }
}
