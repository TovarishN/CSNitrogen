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
    [InlineData("class C { void M() { try {} finally { return; } } }", "return;", "CSN2087", "CS0157")]
    [InlineData("class C { int f; ref int M() { try { return ref f; } finally { return ref f; } } }", "return ref f;", "CSN2087", "CS0157")]
    [InlineData("class C { void M() { return 1; } }", "return 1;", "CSN2088", "CS0127")]
    [InlineData("class C { void M() { void Local() { return 1; } Local(); } }", "return 1;", "CSN2088", "CS0127")]
    [InlineData("class C { void M() { async void Local() { await System.Threading.Tasks.Task.Yield(); return 1; } Local(); } }", "return 1;", "CSN2088", "CS0127")]
    public void Return_checks_match_roslyn(string source, string statement, string parserError, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
        var issue = Assert.Single(parsed.Issues, issue => issue.Code == parserError);
        Assert.Equal(source.LastIndexOf(statement, StringComparison.Ordinal), issue.Span.Start);
        Assert.Equal(statement.Length, issue.Span.Length);
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    [Theory]
    [InlineData("class C { void M() { return /* bare */; } }")]
    [InlineData("class C { void M() { try { return; } finally {} } }")]
    [InlineData("class C { void M() { try {} finally { int Local() { return 1; } _ = Local(); } } }")]
    [InlineData("class C { void M() { try {} finally { System.Func<int> f = () => { return 1; }; _ = f(); } } }")]
    [InlineData("class C { void F() {} void M() => F(); }")]
    public void Returns_stay_within_their_own_function(string source)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Empty(Errors(source));
    }

    [Fact]
    public void Ref_escape_remains_a_compiler_check()
    {
        const string source = "class C { ref int M(int local) { return ref local; } }";
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == "CS8166");
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "prose-review.cs", []));

    private static IEnumerable<Diagnostic> Errors(string source) =>
        Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics
            .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
}
