using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9TopLevelStatementObservationTests
{
    [Theory]
    [InlineData("System.Console.WriteLine(args.Length); class C {}")]
    [InlineData("int F() => 1; System.Console.WriteLine(F());")]
    [InlineData("await System.Threading.Tasks.Task.Yield(); return 1;")]
    [InlineData("await using var f = new System.IO.MemoryStream();")]
    [InlineData("int @await = 1; System.Console.WriteLine(@await);")]
    [InlineData("int x = 1; ref int r = ref x; r++;")]
    [InlineData("int x = 1; ref int r = ref x; r++; async System.Threading.Tasks.Task F() { await System.Threading.Tasks.Task.Yield(); }")]
    [InlineData("{ F(); [assembly: System.CLSCompliant(true)] void F() {} }")]
    public void Top_level_statements_compile_from_csharp9(string source)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8, OutputKind.ConsoleApplication);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9, OutputKind.ConsoleApplication);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().ChildNodes(), n => n is GlobalStatementSyntax);
    }

    [Theory]
    [InlineData("class C {} System.Console.WriteLine(1);", "CS8803")]
    [InlineData("; ;", "CS8937")]
    [InlineData("int await = 1;", "CS4003")]
    [InlineData("lock (new object()) { await System.Threading.Tasks.Task.Yield(); }", "CS1996")]
    [InlineData("yield return 1;", "CS1624")]
    [InlineData("F(); [assembly: System.CLSCompliant(true)] void F() {}", "CS1730")]
    [InlineData("F(); [module: System.CLSCompliant(true)] void F() {}", "CS1730")]
    [InlineData("F(); [@assembly: System.CLSCompliant(true)] void F() {}", "CS1730")]
    public void Roslyn_enforces_placement_and_source_restrictions(string source, string error)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp9, OutputKind.ConsoleApplication).CompilationDiagnostics,
            d => d.Id == error && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Ref_locals_with_top_level_await_require_csharp13()
    {
        const string source = "int x = 1; ref int r = ref x; r++; await System.Threading.Tasks.Task.Yield();";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp12, OutputKind.ConsoleApplication);
        var current = Oracle.Observe(source, LanguageVersion.CSharp13, OutputKind.ConsoleApplication);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS9202");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Executable_output_is_a_compilation_constraint()
    {
        const string source = "System.Console.WriteLine(args.Length);";
        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "program.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp9).CompilationDiagnostics, d => d.Id == "CS8805");
    }
}
