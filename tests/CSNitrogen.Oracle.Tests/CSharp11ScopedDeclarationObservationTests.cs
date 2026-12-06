using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11ScopedDeclarationObservationTests
{
    [Theory]
    [InlineData("class C { void M(scoped ref int x, scoped in int y, scoped out int z, scoped System.Span<int> s) { z = x + y; } }")]
    [InlineData("static class C { static void M(this scoped in int x) {} }")]
    [InlineData("delegate void D(scoped ref int a); class C { D M = delegate(scoped ref int a) {}; }")]
    [InlineData("delegate void D(scoped ref int a); class C { D M = ([A] scoped ref int a) => {}; } class A : System.Attribute {}")]
    [InlineData("struct S { public static S operator +(in S a, S b) => a; public static S operator checked +(scoped in S a, S b) => a; }")]
    [InlineData("class C { int this[scoped in int i] => i; }")]
    [InlineData("class C { void M(ref int p, System.Span<int> s) { for (scoped ref int i=ref p; i<10; i++) {} for (scoped var x=s; false;) {} } }")]
    [InlineData("class C { void M(System.Span<int> s) { foreach (scoped ref readonly int x in s) {} } }")]
    [InlineData("ref struct R { public void Dispose() {} } class C { void M(R p) { using (scoped R s = p) {} using scoped R r = p; } }")]
    [InlineData("ref struct S {} class C { void F(out S x) { x = default; } void M() { F(out scoped S s); F(out scoped var t); } }")]
    [InlineData("ref struct R {} class C { public void Deconstruct(out R r, out int x) { r=default; x=0; } void M() { (scoped R r, int x) = this; } }")]
    public void Scoped_declarations_compile_from_csharp11(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantTokens(), token => token.IsKind(SyntaxKind.ScopedKeyword));
    }

    [Theory]
    [InlineData("class scoped {}", "CS9062")]
    [InlineData("using scoped = System.Int32; class C {}", "CS9062")]
    [InlineData("class C { void M(scoped int x) {} }", "CS9048")]
    [InlineData("class C { void M(scoped ref int x = default) {} }", "CS1741")]
    [InlineData("struct S { public static S operator +(scoped ref S a, S b) => a; }", "CS0631")]
    [InlineData("class C { static ref int M(scoped ref int x) => ref x; }", "CS9075")]
    [InlineData("ref struct R {} class C { static void F(out R x) { x = default; } void M() { F(out scoped R _); } }", "CS9061")]
    [InlineData("ref struct R {} class C { public void Deconstruct(out R r, out int x) { r=default; x=0; } void M() { (scoped R _, int x) = this; } }", "CS9061")]
    [InlineData("class C { static async System.Threading.Tasks.Task M(scoped System.Span<int> s) {} }", "CS4012")]
    [InlineData("class C { void M(scoped int? x) {} }", "CS9048")]
    [InlineData("class C { void M(scoped int[]? x) {} }", "CS9048")]
    [InlineData("class C { void M(scoped (int, int)? x) {} }", "CS9048")]
    public void Roslyn_identifies_invalid_scoped_declarations_and_escapes(string source, string diagnostic)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("class sc\\u006fped {}")]
    [InlineData("using sc\\u006fped = System.Int32; class C {}")]
    [InlineData("ref struct R {} class C { static void F(out R x) { x = default; } void M() { F(out scoped R \\u005f); } }")]
    public void Escaped_names_and_discards_remain_identifiers(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void The_compiler_distinguishes_value_scope_from_reference_scope()
    {
        const string source = """
            public ref struct S {}
            public class C
            {
                public void M(scoped S d, scoped ref S r, S u) {}
            }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp11);
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var method = Assert.IsAssignableFrom<IMethodSymbol>(Assert.Single(compilation.GetTypeByMetadataName("C")!.GetMembers("M")));
        Assert.Equal(ScopedKind.ScopedValue, method.Parameters[0].ScopedKind);
        Assert.Equal(ScopedKind.ScopedRef, method.Parameters[1].ScopedKind);
        Assert.Equal(ScopedKind.None, method.Parameters[2].ScopedKind);
    }
}
