using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10FileScopedNamespaceObservationTests
{
    [Theory]
    [InlineData("namespace N;")]
    [InlineData("namespace A.@class; class C {} interface I {}")]
    [InlineData("using System; [assembly: CLSCompliant(true)] namespace N; using System.Text; struct S {}")]
    [InlineData("global using System; namespace N; using Text = System.Text; class C { DateTime T; Text.StringBuilder B = new(); }")]
    [InlineData("namespace N; record R(int X); delegate void D();")]
    public void File_scoped_namespace_declarations_compile_from_csharp10(string source)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp9);
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var root = Assert.IsType<CompilationUnitSyntax>(current.Tree.GetRoot());
        Assert.IsType<FileScopedNamespaceDeclarationSyntax>(Assert.Single(root.Members));
    }

    [Theory]
    [InlineData("namespace First; namespace Second;")]
    [InlineData("namespace N; namespace Other {}")]
    [InlineData("namespace Other {} namespace N;")]
    [InlineData("namespace Outer { namespace N; class C {} }")]
    [InlineData("class First {} namespace N; class C {}")]
    [InlineData("System.Console.WriteLine(0); namespace N;")]
    [InlineData("namespace N; System.Console.WriteLine(0);")]
    [InlineData("namespace N; class C {} using System;")]
    [InlineData("namespace N; global using System;")]
    [InlineData("namespace N; [assembly: System.CLSCompliant(true)] class C {}")]
    [InlineData("namespace N<T>;")]
    [InlineData("namespace A::B;")]
    [InlineData("namespace N;;")]
    public void Invalid_file_scoped_namespace_forms_report_compiler_errors(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp10, OutputKind.ConsoleApplication);
        Assert.Contains(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Id != "CS5001");
    }
}
