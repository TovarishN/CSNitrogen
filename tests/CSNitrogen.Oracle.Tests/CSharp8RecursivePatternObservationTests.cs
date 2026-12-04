using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8RecursivePatternObservationTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is string { Length: 1, }; }")]
    [InlineData("class C { bool M(object x) => x is {}; }")]
    [InlineData("class C { bool M((int,(int,int)) x) => x is var (a, (_, b)); }")]
    [InlineData("class C { bool M((int,int) x) => x is (1, _); }")]
    [InlineData("class P { public void Deconstruct(out int X) { X = 1; } bool M(P x) => x is (X: 1); }")]
    [InlineData("class P { public void Deconstruct(out int X) { X = 1; } bool M(P x) => x is (1) p; }")]
    [InlineData("class C { int M(int a, int b) { switch (a, b) { case (0, 0): return 1; default: return 0; } } }")]
    [InlineData("class C { int M(object x) { switch (x) { case string { Length: var n } when n > 0: return n; default: return 0; } } }")]
    public void Recursive_forms_compile_from_csharp8(string source)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var nodes = current.Tree.GetRoot().DescendantNodes();
        Assert.Contains(nodes, n => n is RecursivePatternSyntax or VarPatternSyntax);
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is string? {}; }", "CS8116")]
    [InlineData("class C { bool M(object x) => x is (1, 2,); }", "CS8504")]
    [InlineData("class C { bool M(string x) => x is { Length.Value: 1 }; }", "CS8400")]
    public void Invalid_or_later_pattern_forms_have_compiler_witnesses(string source, string diagnostic)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == diagnostic);
    }
}
