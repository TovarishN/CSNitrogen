using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8BindingObservationTests
{
    [Theory]
    [InlineData("class C { bool M<T>(T value) => value is null; }", "CS8511")]
    [InlineData("struct Box<T> { public T Value; } class C { static void F<T>() where T : unmanaged {} void M() => F<Box<int>>(); }", "CS8370")]
    public void Existing_syntax_has_new_binding_acceptance_in_csharp8(string source, string priorDiagnostic)
    {
        AssertAcceptedSyntaxInBothVersions(source);
        var prior = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.Contains(prior.CompilationDiagnostics,
            d => d.Id == priorDiagnostic && d.Severity == DiagnosticSeverity.Error);
        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Accessor_obsolescence_follows_the_bound_accessor()
    {
        const string source = "class C { int P { [System.Obsolete(\"getter only\")] get; set; } " +
            "void Write() { P = 1; } int Read() => P; }";
        AssertAcceptedSyntaxInBothVersions(source);
        var prior = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.Contains(prior.CompilationDiagnostics,
            d => d.Id == "CS8370" && d.Severity == DiagnosticSeverity.Error);

        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var warning = Assert.Single(current.CompilationDiagnostics, d => d.Id == "CS0618");
        Assert.Contains("getter only", warning.GetMessage());
        Assert.Equal(source.LastIndexOf("P;", StringComparison.Ordinal), warning.Location.SourceSpan.Start);
    }

    private static void AssertAcceptedSyntaxInBothVersions(string source)
    {
        using var prior = CSharpParser.Parse(new(source, "CSharp7_3", "binding.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp8", "binding.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        foreach (var version in new[] { LanguageVersion.CSharp7_3, LanguageVersion.CSharp8 })
            Assert.DoesNotContain(Oracle.Observe(source, version).SyntaxDiagnostics,
                d => d.Severity == DiagnosticSeverity.Error);
    }
}
