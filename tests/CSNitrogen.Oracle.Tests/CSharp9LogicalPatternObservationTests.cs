using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9LogicalPatternObservationTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is not null; }", SyntaxKind.NotPattern, "not null")]
    [InlineData("class C { bool M(object x) => x is not int; }", SyntaxKind.NotPattern, "not int")]
    [InlineData("class C { bool M(int x, bool ready) => x is not 0 && ready; }", SyntaxKind.NotPattern, "not 0")]
    [InlineData("class C { bool M(object x) => x is int and > 0; }", SyntaxKind.AndPattern, "int and > 0")]
    [InlineData("class C { bool M(int x) => x is 1 or 2 and not 3; }", SyntaxKind.OrPattern, "1 or 2 and not 3")]
    [InlineData("class C { bool M(int x) => x is (1 or 2) and not 3; }", SyntaxKind.AndPattern, "(1 or 2) and not 3")]
    [InlineData("class C { bool M(object x) => x is { } and not string; }", SyntaxKind.AndPattern, "{ } and not string")]
    [InlineData("class C { bool M(object x) => x is (int) and > 0; }", SyntaxKind.AndPattern, "(int) and > 0")]
    [InlineData("class C { int P; bool M(C x) => x is { P: 1 or 2 }; }", SyntaxKind.OrPattern, "1 or 2")]
    [InlineData("class C { int M(int x) => x switch { >= 1 and <= 3 when x != 2 => 1, _ => 0 }; }", SyntaxKind.AndPattern, ">= 1 and <= 3")]
    [InlineData("class C { int M(int x) { switch (x) { case 1 or 2: return 1; default: return 0; } } }", SyntaxKind.OrPattern, "1 or 2")]
    [InlineData("class C { const int A = 1; bool M(int x) => x is (A) or 2; }", SyntaxKind.OrPattern, "(A) or 2")]
    [InlineData("class C { const int and = 2; bool M(int x) => x is not (int)and; }", SyntaxKind.NotPattern, "not (int)and")]
    [InlineData("class C { int P; bool M(C x) => x is not { P: 1 } and; }", SyntaxKind.NotPattern, "not { P: 1 } and")]
    [InlineData("class C { const int and = 2; bool M(int x) => x is 0 or (System.Int32)and; }", SyntaxKind.OrPattern, "0 or (System.Int32)and")]
    [InlineData("class C { bool M(object x) => x is not int is bool; }", SyntaxKind.NotPattern, "not int")]
    [InlineData("class C { bool M(object x) => x is not int as object != null; }", SyntaxKind.NotPattern, "not int")]
    [InlineData("class C { bool M(object x, bool ready) => x switch { not int when ready => true, _ => false }; }", SyntaxKind.NotPattern, "not int")]
    [InlineData("class C { bool M(object x, bool ready) => x switch { string or int when ready => true, _ => false }; }", SyntaxKind.OrPattern, "string or int")]
    [InlineData("class C { bool M(object x, bool ready) { switch (x) { case not int when ready: return true; default: return false; } } }", SyntaxKind.NotPattern, "not int")]
    [InlineData("class C { bool M(int x) => x is not (1 or 2); }", SyntaxKind.NotPattern, "not (1 or 2)")]
    [InlineData("class C { bool M(object x) => x is not {}; }", SyntaxKind.NotPattern, "not {}")]
    [InlineData("class C { bool M(object x, bool ready) => x is not int ? ready : true; }", SyntaxKind.NotPattern, "not int")]
    [InlineData("class C { bool M(object x, bool ready) => x is int or string ? ready : true; }", SyntaxKind.OrPattern, "int or string")]
    [InlineData("class C { bool M(object x, bool ready) => x is not int[] ? ready : true; }", SyntaxKind.NotPattern, "not int[]")]
    public void Logical_patterns_compile_from_csharp9(string source, SyntaxKind kind, string text)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes(), node => node.IsKind(kind) && node.ToString() == text);
    }

    [Fact]
    public void Pattern_variable_binding_is_checked_by_the_compiler()
    {
        const string source = "class C { bool M(object x) => x is int i or string s; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS8780");
        Assert.Single(current.Tree.GetRoot().DescendantNodes(), node => node.IsKind(SyntaxKind.OrPattern));
    }
}
