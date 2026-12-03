using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8StaticLocalFunctionObservationTests
{
    [Theory]
    [InlineData("static unsafe async")]
    [InlineData("unsafe static async")]
    [InlineData("async static unsafe")]
    [InlineData("async unsafe static")]
    [InlineData("static async unsafe")]
    [InlineData("unsafe async static")]
    public void Mixed_local_modifiers_compile_from_csharp8(string modifiers)
    {
        string source = "class C { void M() { " + modifiers + " System.Threading.Tasks.Task F() {} } }";
        var before = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8370");

        var after = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var local = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<LocalFunctionStatementSyntax>());
        Assert.Equal(modifiers.Split(' '), local.Modifiers.Select(token => token.Text));
    }

    [Fact]
    public void Capture_requires_binding_inside_a_static_local_function()
    {
        const string source = "class C { int M(int x) { static int F() => x; return F(); } }";
        using var parsed = CSharpParser.Parse(new(source, "CSharp8", "static-local.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var observation = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.Contains(observation.CompilationDiagnostics, d => d.Id == "CS8421");
    }
}
