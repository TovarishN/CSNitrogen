using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9LocalFunctionAttributeObservationTests
{
    [Theory]
    [InlineData("[A] void F() {}")]
    [InlineData("[method: A] [return: A] int F() => 1;")]
    [InlineData("void F([A] params int[] values) {}")]
    [InlineData("T F<[A] T>(T x) => x;")]
    [InlineData("[A] static async System.Threading.Tasks.Task F() { await System.Threading.Tasks.Task.Yield(); }")]
    public void Local_function_attributes_compile_from_csharp9(string declaration)
    {
        string source = $"class A : System.Attribute {{}} class C {{ void M() {{ {declaration} }} }}";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var local = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<LocalFunctionStatementSyntax>());
        Assert.Contains(local.DescendantNodes(), n => n is AttributeListSyntax);
    }

    [Theory]
    [InlineData("if (b) [System.Obsolete] void F() {}", "CS1023")]
    [InlineData("[System.Obsolete] int x = 1;", "CS7014")]
    public void Attributes_require_a_local_function_declaration_in_a_statement_list(string statement, string error)
    {
        string source = $"class C {{ void M(bool b) {{ {statement} }} }}";
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp9).CompilationDiagnostics, d => d.Id == error);
    }

    [Fact]
    public void Conditional_attribute_requirements_depend_on_binding()
    {
        const string source = "class C { void M() { [System.Diagnostics.Conditional(\"DEBUG\")] void F() {} } }";
        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "conditional-local-function.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var observed = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(observed.CompilationDiagnostics, d => d.Id == "CS8783");
    }
}
