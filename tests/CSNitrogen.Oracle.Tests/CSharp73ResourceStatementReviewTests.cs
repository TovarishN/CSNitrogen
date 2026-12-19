using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp73ResourceStatementReviewTests
{
    [Theory]
    [InlineData("class C { void M(object gate) { lock (gate) {} } }", "LockStatement")]
    [InlineData("using System.Threading.Tasks; class C { async Task M() { lock (await Task.FromResult(new object())) {} } }", "LockStatement")]
    [InlineData("using System; using System.Threading.Tasks; class C { void M(object gate) { lock (gate) { Func<Task> f = async () => { await Task.Yield(); }; _ = f; } } }", "LockStatement")]
    [InlineData("class C { void M(System.IDisposable d) { using (d) {} } }", "UsingStatement")]
    [InlineData("using System.IO; class C { void M() { using (MemoryStream a = new MemoryStream(), b = new MemoryStream()) {} } }", "UsingStatement")]
    [InlineData("unsafe class C { void M(int[] items) { fixed (int* p = items) {} } }", "FixedStatement")]
    [InlineData("unsafe class C { int item; public ref int GetPinnableReference() => ref item; void M(C value) { fixed (int* p = value) {} } }", "FixedStatement")]
    public void Legal_resource_statements_compile_and_have_the_expected_tree(string source, string kind)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), node =>
            tree.Language!.GetKindName(tree.Kind(node)) == kind);
        Assert.Empty(Errors(source));
    }

    [Fact]
    public void Await_in_the_lock_body_is_rejected_by_both()
    {
        const string source = "using System.Threading.Tasks; class C { async Task M(object gate) { lock (gate) { await Task.Yield(); } } }";
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2050");
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == "CS1996");
    }

    [Theory]
    [InlineData("class C { void M() { lock (1) {} } }", "CS0185")]
    [InlineData("class C { void M() { using (1) {} } }", "CS1674")]
    [InlineData("class C { void M() { using (System.IDisposable resource) {} } }", "CS0210")]
    [InlineData("class C { void M(System.IDisposable value) { using (System.IDisposable resource = value) { resource = null; } } }", "CS1656")]
    [InlineData("unsafe class C { void M(int[] items) { fixed (int* p = items) { p = null; } } }", "CS1656")]
    [InlineData("unsafe class C { void M() { int value = 0; fixed (int* p = &value) {} } }", "CS0213")]
    public void Compiler_reports_resource_constraints_beyond_the_current_parser_checks(string source, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "resource-review.cs", []));

    private static IEnumerable<Diagnostic> Errors(string source) =>
        Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics
            .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
}
