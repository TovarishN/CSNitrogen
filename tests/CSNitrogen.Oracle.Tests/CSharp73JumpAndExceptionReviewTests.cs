using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp73JumpAndExceptionReviewTests
{
    [Theory]
    [InlineData("class C { void M(bool b) { try {} finally { while (b) { break; } } } }", "JumpStatement")]
    [InlineData("class C { void M(bool b) { try {} finally { while (b) { b = false; continue; } } } }", "JumpStatement")]
    [InlineData("class C { void M() { try {} finally { goto Done; Done: ; } } }", "LabeledStatement")]
    [InlineData("class C { int M(int x) { switch (x) { case 0: goto case 1; case 1: return 1; default: return 0; } } }", "JumpStatement")]
    [InlineData("class C { void M(bool b) { try {} catch when (b) { throw; } catch {} } }", "JumpStatement")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M() { try { yield return 1; } finally {} } }", "YieldReturnStatement")]
    [InlineData("class C { void M() { try {} finally { goto @Done /* target */; Done: ; } } }", "LabeledStatement")]
    [InlineData("class C { int M(int x) { const int K = 1; switch (x) { case 0: goto case 1; case K: return 1; default: return 0; } } }", "JumpStatement")]
    [InlineData("class C { void M(bool b) { while (b) { switch (b) { case true: b = false; continue; } } } }", "JumpStatement")]
    public void Legal_jump_and_exception_contexts_compile(string source, string kind)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), node =>
            tree.Language!.GetKindName(tree.Kind(node)) == kind);
        Assert.Empty(Errors(source));
    }

    [Theory]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M() { try {} finally { yield return 1; } } }", "CS1625")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M() { try { yield return 1; } catch {} } }", "CS1626")]
    public void Iterator_placement_is_already_checked(string source, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Severity == Nitrogen.DiagnosticSeverity.Error);
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    [Theory]
    [InlineData("class C { void M(bool b) { while (b) { try {} finally { break; } } } }", "CSN2091", "CS0157")]
    [InlineData("class C { void M(bool b) { while (b) { try {} finally { continue; } } } }", "CSN2091", "CS0157")]
    [InlineData("class C { void M() { try {} finally { goto Done; } Done: ; } }", "CSN2091", "CS0157")]
    [InlineData("class C { void M() { break; } }", "CSN2090", "CS0139")]
    [InlineData("class C { void M() { continue; } }", "CSN2090", "CS0139")]
    [InlineData("class C { void M() { goto case 1; } }", "CSN2090", "CS0153")]
    [InlineData("class C { int M(int x, bool b) { switch (x) { case 0: goto case 1; case 1 when b: return 1; default: return 0; } } }", "CSN2093", "CS0159")]
    [InlineData("class C { void M() { throw; } }", "CSN2092", "CS0156")]
    [InlineData("class C { void M() { try {} catch { void Local() { throw; } Local(); } } }", "CSN2092", "CS0156")]
    [InlineData("class C { void M() { goto default; } }", "CSN2090", "CS0153")]
    [InlineData("class C { void M(int x) { switch (x) { case 0: goto default; } } }", "CSN2093", "CS0159")]
    [InlineData("class C { void M() { try {} finally { goto @Done /* target */; } Done: ; } }", "CSN2091", "CS0157")]
    public void Invalid_jump_and_rethrow_contexts_report_source_diagnostics(string source, string parserError, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == parserError && issue.Severity == Nitrogen.DiagnosticSeverity.Error);
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    [Theory]
    [InlineData("class C { void M() { goto } }")]
    [InlineData("class C { void M(int x) { switch (x) { case : goto case 1; } } }")]
    public void Incomplete_jumps_and_labels_preserve_parser_recovery(string source)
    {
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "jump-review.cs", []));

    private static IEnumerable<Diagnostic> Errors(string source) =>
        Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics
            .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
}
