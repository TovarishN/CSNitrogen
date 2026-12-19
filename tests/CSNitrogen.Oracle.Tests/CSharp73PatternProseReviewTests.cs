using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp73PatternProseReviewTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is int n && n > 0; }", "DeclarationPattern")]
    [InlineData("class C { bool M(object x) => x is int _; }", "DeclarationPattern")]
    [InlineData("class C { bool M(object x) => x is var value && value == null; }", "VarPattern")]
    [InlineData("class C { bool M(object x) => x is null; }", "IsConstantPatternExpression")]
    [InlineData("class C { const int K = 1; bool M(object x) => x is K + 1; }", "IsConstantPatternExpression")]
    [InlineData("class C { int M(object x, bool b) { switch (x) { case object _ when b: return 1; case string s: return s.Length; default: return 0; } } }", "PatternSwitchLabel")]
    public void Legal_pattern_contexts_compile_and_keep_their_tree(string source, string kind)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), node =>
            tree.Language!.GetKindName(tree.Kind(node)) == kind);
        Assert.Empty(Errors(source));
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is int? n; }")]
    [InlineData("class C { bool M(object x) => x is default; }")]
    public void Source_local_pattern_restrictions_reject_the_same_forms(string source)
    {
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2075");
        Assert.NotEmpty(Errors(source));
    }

    [Theory]
    [InlineData("class C { bool M(int x) => x is string value; }", "CS8121")]
    [InlineData("class C { int M(int x, int candidate) { switch (x) { case candidate: return 1; default: return 0; } } }", "CS9135")]
    [InlineData("class C { int M(object x) { switch (x) { case int n when 1: return n; default: return 0; } } }", "CS0029")]
    [InlineData("class C { int M(object x) { switch (x) { case object _: return 1; case string s: return s.Length; default: return 0; } } }", "CS8120")]
    [InlineData("class var {} class C { bool M(object x) => x is var value; }", "CS8508")]
    public void Pattern_applicability_and_subsumption_are_compiler_checks(string source, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "pattern-prose-review.cs", []));

    private static IEnumerable<Diagnostic> Errors(string source) =>
        Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics
            .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
}
