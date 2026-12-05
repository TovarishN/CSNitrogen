using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11FileLocalTypeObservationTests
{
    [Theory]
    [InlineData("file class C {}")]
    [InlineData("namespace N; file readonly struct S {}")]
    [InlineData("namespace N { file interface I {} }")]
    [InlineData("file enum E { A }")]
    [InlineData("file delegate void D();")]
    [InlineData("file record R(int X);")]
    [InlineData("file record class R(int X);")]
    [InlineData("file readonly partial record struct R(int X);")]
    [InlineData("file ref struct S {}")]
    public void File_modifier_is_typed_as_a_keyword_and_requires_csharp11(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var keyword = Assert.Single(after.Tree.GetRoot().DescendantTokens(), t => t.IsKind(SyntaxKind.FileKeyword));
        Assert.Equal("file", keyword.Text);
    }

    [Theory]
    [InlineData("public file class C {}", "CS9052")]
    [InlineData("file internal struct S {}", "CS9052")]
    [InlineData("file file interface I {}", "CS1004")]
    [InlineData("class C { file class N {} }", "CS9054")]
    [InlineData("interface I { file class N {} }", "CS9054")]
    [InlineData("class C { file int field; }", "CS0106")]
    [InlineData("class C { file void M() {} }", "CS0106")]
    [InlineData("class file<T> {}", "CS9056")]
    [InlineData("class C<file> {}", "CS9056")]
    [InlineData("class C { void M<file>() {} }", "CS9056")]
    [InlineData("class C { void M() { void Local<file>() {} Local<int>(); } }", "CS9056")]
    [InlineData("using file = System.String; class C {}", "CS9056")]
    [InlineData("global using /*keep*/ file = System.String; class C {}", "CS9056")]
    public void Invalid_file_uses_report_source_local_compiler_errors(string source, string code)
    {
        var observed = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(observed.CompilationDiagnostics, d => d.Id == code);
    }

    [Theory]
    [InlineData("struct @file {} class C { @file field; @file Get() => field; }")]
    [InlineData("struct @file {} class C { ref file Get(ref @file x) => ref x; }")]
    [InlineData("class C { int file; int M(int file) => file; }")]
    [InlineData("namespace file; class @file {}")]
    [InlineData("class f\\u0069le {}")]
    [InlineData("class C<@file> {}")]
    [InlineData("using @file = System.String; class C {}")]
    public void Non_modifier_identifier_contexts_still_compile(string source)
    {
        var observed = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(observed.SyntaxDiagnostics);
        Assert.DoesNotContain(observed.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(observed.Tree.GetRoot().DescendantTokens(), t => t.IsKind(SyntaxKind.FileKeyword));
    }

    [Fact]
    public void A_reference_from_a_different_file_requires_compiler_binding()
    {
        var compilation = Oracle.Compile("namespace N; file class Local {}", LanguageVersion.CSharp11);
        var reference = CSharpSyntaxTree.ParseText("namespace N; class C { Local Field; }",
            new CSharpParseOptions(LanguageVersion.CSharp11), "reference.cs");
        Assert.Empty(reference.GetDiagnostics());
        Assert.Contains(compilation.AddSyntaxTrees(reference).GetDiagnostics(), d => d.Id == "CS0246");
    }
}
