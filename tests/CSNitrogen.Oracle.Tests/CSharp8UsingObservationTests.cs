using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8UsingObservationTests
{
    [Theory]
    [InlineData("void M(System.IDisposable r) { using var x = r; }")]
    [InlineData("void M(System.IDisposable r) { using System.IDisposable x = r, y = r; }")]
    [InlineData("async System.Threading.Tasks.Task M(System.IAsyncDisposable r) { await using var x = r; }")]
    [InlineData("async System.Threading.Tasks.Task M(System.IAsyncDisposable r) { await using (r) {} }")]
    public void Using_declarations_and_asynchronous_using_compile_from_csharp8(string member)
    {
        string source = "class C { " + member + " }";
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        Assert.DoesNotContain(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics,
            d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("label:", false)]
    public void The_switch_section_restriction_applies_to_direct_declarations(string label, bool rejected)
    {
        string source = "class C { void M(int n, System.IDisposable r) { switch(n) { case 0: " +
            label + " using var x = r; break; } } }";
        var observation = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.Equal(rejected, observation.CompilationDiagnostics.Any(d => d.Id == "CS8647"));
        Assert.Equal(rejected, observation.CompilationDiagnostics.Any(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void Pattern_based_disposal_reuses_the_original_using_statement_syntax()
    {
        const string source = "ref struct R { public void Dispose(){} } class C { void M(R r){ using(r){} } }";
        using var prior = CSharpParser.Parse(new(source, "CSharp7_3", "using.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp8", "using.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        Assert.DoesNotContain(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics,
            d => d.Severity == DiagnosticSeverity.Error);
    }
}
