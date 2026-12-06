using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11ListPatternObservationTests
{
    [Theory]
    [InlineData("class C { bool M(int[] x) => x is []; }", 1, 0)]
    [InlineData("class C { bool M(int[] x) => x is [1, > 2,]; }", 1, 0)]
    [InlineData("class C { bool M(int[] x) => x is [1, .. var tail] all && all.Length == tail.Length + 1; }", 1, 1)]
    [InlineData("class C { bool M(int[][] x) => x is [[1, ..], [.., 2]]; }", 3, 2)]
    [InlineData("class C { bool M(int[] x) => x is [.. [1, 2]]; }", 2, 1)]
    [InlineData("class C { bool M(object[] x) => x is [string]; }", 1, 0)]
    [InlineData("class C { bool M(int[] x) => x is not ([]) and ([1, ..] or [2]); }", 3, 1)]
    [InlineData("class C { bool M((int[], int[]) x) => x is ([1], [2, ..]); }", 2, 1)]
    [InlineData("class C { int[] Items; bool M(C x) => x is { Items: [.., 1] }; }", 1, 1)]
    [InlineData("class C { int M(int[] x) => x switch { [1, ..] when x.Length > 1 => 1, [] => 0, _ => -1 }; }", 2, 1)]
    [InlineData("class C { int M(int[] x) { switch (x) { case [1] all when all.Length > 0: return 1; default: return 0; } } }", 1, 0)]
    public void Roslyn_compiles_list_and_slice_patterns_from_csharp11(string source, int lists, int slices)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var nodes = after.Tree.GetRoot().DescendantNodes().ToArray();
        Assert.Equal(lists, nodes.OfType<ListPatternSyntax>().Count());
        Assert.Equal(slices, nodes.OfType<SlicePatternSyntax>().Count());
    }

    [Theory]
    [InlineData("class C { bool M(int[] x) => x is [.., ..]; }")]
    [InlineData("class C { bool M(int[] x) => x is ..; }")]
    [InlineData("class C { bool M(int[] x) => x is [not ..]; }")]
    [InlineData("class C { bool M(int[] x) => x is [(..)]; }")]
    [InlineData("class C { bool M(int[] x) => x is { Length: .. }; }")]
    [InlineData("class C { int M(int[] x) => x switch { .. => 1, _ => 0 }; }")]
    public void Roslyn_requires_one_direct_slice_per_list(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS8980");
    }

    [Theory]
    [InlineData("class C { bool M(object[] x) => x is [(.. as object)]; }")]
    [InlineData("class C { bool M(object[] x) => x is [(.. == null)]; }")]
    [InlineData("class C { bool M(object[] x) => x is ((.. as object)); }")]
    [InlineData("class C { void M(int[] x) { switch (x) { case .. as object: break; } } }")]
    [InlineData("class C { void M(int[] x) { switch (x) { case not .. as object: break; } } }")]
    public void Roslyn_commits_to_a_leading_slice_during_pattern_recovery(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes(), n => n is SlicePatternSyntax);
    }

    [Fact]
    public void The_compiler_checks_the_input_type_for_list_patterns()
    {
        var current = Oracle.Observe("class C { bool M(object x) => x is [1]; }", LanguageVersion.CSharp11);
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS8985");
    }
}
