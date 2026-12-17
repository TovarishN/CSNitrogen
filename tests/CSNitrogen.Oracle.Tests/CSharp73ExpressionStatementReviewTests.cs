using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp73ExpressionStatementReviewTests
{
    [Theory]
    [InlineData("class C { int M() { int Local() => 1; return Local(); } }", "LocalFunctionStatement")]
    [InlineData("class C { object M(object x) => x ?? throw new System.Exception(); }", "ThrowExpression")]
    [InlineData("class C { int M(bool b) => b ? throw new System.Exception() : 1; }", "ThrowExpression")]
    [InlineData("class C { int f; ref int M() { return ref f; } }", "RefReturnStatement")]
    [InlineData("class C { int f, g; ref int M(bool b) => ref (b ? ref f : ref g); }", "RefConditionalExpression")]
    [InlineData("class C { void M() { int x = 1, y = 2; ref int r = ref x; r = ref y; } }", "RefAssignmentExpression")]
    [InlineData("class C { int M(object x) { switch (x) { case int n when n > 0: return n; default: return 0; } } }", "PatternSwitchLabel")]
    [InlineData("class C { void M(System.Span<int> items) { foreach (ref readonly int item in items) {} } }", "ReferenceForeach")]
    public void Reviewed_forms_have_a_typed_tree_and_compile(string source, string kind)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), node =>
            tree.Language!.GetKindName(tree.Kind(node)) == kind);
        Assert.Empty(Errors(source));
    }

    [Theory]
    [InlineData("class C { void M(bool b) { if (b) void Local() {} } }", "CS1023")]
    [InlineData("class C { object M() { return throw new System.Exception(); } }", "CS8115")]
    [InlineData("class C { int f; int M() { return ref f; } }", "CS8149")]
    [InlineData("class C { int f; ref int M() { return f; } }", "CS8150")]
    public void Source_local_restrictions_reject_the_same_forms(string source, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Severity == Nitrogen.DiagnosticSeverity.Error);
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    [Theory]
    [InlineData("class C { ref int M(int local) { return ref local; } }", "CS8166")]
    [InlineData("class C { void M() { try {} finally { return; } } }", "CS0157")]
    [InlineData("class C { void M() { return 1; } }", "CS0127")]
    public void Compiler_checks_go_beyond_the_current_source_local_checks(string source, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "prose-review.cs", []));

    private static IEnumerable<Diagnostic> Errors(string source) =>
        Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics
            .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
}
