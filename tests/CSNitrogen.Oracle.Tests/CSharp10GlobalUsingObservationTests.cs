using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10GlobalUsingObservationTests
{
    [Theory]
    [InlineData("global using System; class C { DateTime F; }")]
    [InlineData("global using static System.Math; class C { double F = Sqrt(4); }")]
    [InlineData("global using Map = System.Collections.Generic.Dictionary<string, int>; class C { Map F = new(); }")]
    [InlineData("global using global::System; using System.Text; namespace N { using System.IO; class C {} }")]
    public void Global_usings_compile_from_csharp10(string source)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp9);
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var unit = Assert.IsType<CompilationUnitSyntax>(current.Tree.GetRoot());
        Assert.Single(unit.Usings, directive => directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword));
    }

    [Theory]
    [InlineData("using System; global using System.Text; class C {}", "CS8915")]
    [InlineData("namespace N { global using System; class C {} }", "CS8914")]
    [InlineData("global using static S = System.Math;", "CS8085")]
    public void Roslyn_reports_source_local_global_using_restrictions(string source, string diagnostic)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Imports_from_peer_global_directives_do_not_participate_in_binding()
    {
        const string source = "global using N; global using Alias = T; namespace N { public class T {} }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS0246");
    }
}
