using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nitrogen;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp12RefReadonlyParameterObservationTests
{
    [Theory]
    [InlineData("class C { void M(ref readonly int x) {} }")]
    [InlineData("class C { void M(ref /* trivia */ readonly int x) {} }")]
    [InlineData("class C { void M(scoped ref readonly int x) {} }")]
    [InlineData("class C { void M(ref readonly int x = 1) {} }")]
    [InlineData("class C { C(ref readonly int x) {} }")]
    [InlineData("class C { int this[ref readonly int x] => x; }")]
    [InlineData("interface I { int this[ref readonly int x] { get; } }")]
    [InlineData("class C { void M() { void L(ref readonly int x) {} } }")]
    [InlineData("delegate void D(ref readonly int x);")]
    [InlineData("delegate void D(ref readonly int x); class C { D F() => delegate(ref readonly int x) {}; }")]
    [InlineData("delegate void D(ref readonly int x); class C { D F() => (ref readonly int x) => {}; }")]
    [InlineData("static class E { public static int M(this ref readonly int x) => x; }")]
    [InlineData("static class E { public static int M(ref readonly this int x) => x; }")]
    [InlineData("static class E { public static int M(this scoped ref readonly int x) => x; }")]
    [InlineData("record R(ref readonly int X);")]
    [InlineData("record struct R(ref readonly int X);")]
    [InlineData("unsafe class C { delegate*<ref readonly int, void> P; }")]
    [InlineData("unsafe class C { delegate* unmanaged[Cdecl]<ref readonly int, ref readonly int> P; }")]
    public void Declaration_modes_match_roslyn_spans(string source)
    {
        var oracle = Observe(source, LanguageVersion.CSharp12);
        Assert.DoesNotContain(oracle.GetDiagnostics(), item => item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        var root = oracle.SyntaxTrees.Single().GetRoot();
        using var candidate = CSharpParser.Parse(Request(source));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues.Select(issue => issue.Message)));
        var expected = root.DescendantNodes().OfType<ParameterSyntax>().Select(node => node.Modifiers)
            .Concat(root.DescendantNodes().OfType<FunctionPointerParameterListSyntax>()
                .SelectMany(node => node.Parameters.SkipLast(1).Select(parameter => parameter.Modifiers)))
            .Where(modifiers => modifiers.Any(SyntaxKind.RefKeyword) && modifiers.Any(SyntaxKind.ReadOnlyKeyword))
            .Select(modifiers => (Start: modifiers.First(t => t.IsKind(SyntaxKind.RefKeyword)).SpanStart,
                End: modifiers.First(t => t.IsKind(SyntaxKind.ReadOnlyKeyword)).Span.End))
            .Order().ToArray();
        var actual = ModeNodes(candidate.Tree).Select(node =>
        {
            var span = candidate.Tree.Span(node);
            return (span.Start, span.End);
        }).Order().ToArray();
        Assert.NotEmpty(expected);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("struct C { public static C operator +(ref readonly C x, C y) => y; }", "CS0631")]
    [InlineData("struct C { public static implicit operator int(ref readonly C x) => 0; }", "CS0631")]
    [InlineData("struct C { public static explicit operator checked int(ref readonly C x) => 0; public static explicit operator int(in C x) => 0; }", "CS0631")]
    [InlineData("interface I<T> where T : I<T> { static abstract T operator checked +(ref readonly T x, T y); static abstract T operator +(in T x, T y); }", "CS0631")]
    [InlineData("class C { async System.Threading.Tasks.Task M(ref readonly int x) { await System.Threading.Tasks.Task.Yield(); } }", "CS1988")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M(ref readonly int x) { yield return x; } }", "CS1623")]
    [InlineData("static class E { public static int M(int y, this ref readonly int x) => x; }", "CS1100")]
    [InlineData("static class E { public static int M(this ref readonly int x = 1) => x; }", "CS1743")]
    [InlineData("static class E { public static int M(this ref readonly this int x) => x; }", "CS1107")]
    [InlineData("static class E { public static int M(scoped ref readonly this int x) => x; }", "CS1031")]
    [InlineData("class C { void M(readonly ref int x) {} }", "CS9190")]
    [InlineData("class C { void M(ref readonly readonly int x) {} }", "CS1107")]
    [InlineData("class C { void M(readonly int x) {} }", "CS9190")]
    [InlineData("class C { void M(int x) { M(ref readonly x); } }", "CS1525")]
    public void Restrictions_agree_with_roslyn(string source, string diagnostic)
    {
        var oracle = Observe(source, LanguageVersion.CSharp12);
        Assert.Contains(oracle.GetDiagnostics(), item => item.Id == diagnostic && item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        using var candidate = CSharpParser.Parse(Request(source));
        Assert.False(candidate.Accepted);
    }

    [Theory]
    [InlineData("CSharp11", false)]
    [InlineData("CSharp12", true)]
    [InlineData("CSharp13", true)]
    [InlineData("CSharp14", true)]
    public void Version_selection_gates_parameter_modes_and_retains_returns(string profile, bool supported)
    {
        using var declaration = CSharpParser.Parse(Request("class C { void M(ref readonly int x) {} }", profile));
        using var pointer = CSharpParser.Parse(Request("unsafe class C { delegate*<ref readonly int, void> P; }", profile));
        using var returns = CSharpParser.Parse(Request("unsafe class C { delegate*<ref readonly int> P; }", profile));
        Assert.Equal(supported, declaration.Accepted);
        Assert.Equal(supported, pointer.Accepted);
        Assert.True(returns.Accepted);
        Assert.Empty(ModeNodes(returns.Tree));
    }

    private static CSharpCompilation Observe(string source, LanguageVersion version) =>
        Oracle.Compile(source, version).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

    private static IEnumerable<int> ModeNodes(Nitrogen.SyntaxTree tree) => Enumerable.Range(0, tree.NodeCount)
        .Where(node => tree.Language!.GetKindName(tree.Kind(node)) == "RefReadonlyParameter");

    private static ParseRequest Request(string source, string profile = "CSharp12") => new(source, profile, "readonly-parameters.cs", []);
}
