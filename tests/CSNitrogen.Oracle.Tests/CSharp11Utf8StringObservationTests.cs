using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11Utf8StringObservationTests
{
    [Theory]
    [InlineData("\"hello\"u8")]
    [InlineData("\"😀é\"U8")]
    [InlineData("\"\"u8")]
    [InlineData("\"\\u00e9\\0\"u8")]
    [InlineData("@\"a\"\"b\"u8")]
    [InlineData("@\"a\r\nb\"U8")]
    public void Quoted_suffix_forms_are_utf8_tokens_from_csharp11(string literal)
    {
        string source = $"class C {{ System.ReadOnlySpan<byte> M() => {literal}; }}";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp10);
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8936");
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var token = Assert.Single(current.Tree.GetRoot().DescendantTokens(), t => t.IsKind(SyntaxKind.Utf8StringLiteralToken));
        Assert.Equal(literal, token.Text);
        Assert.Equal(source.IndexOf(literal, StringComparison.Ordinal), token.SpanStart);
    }

    [Theory]
    [InlineData("\"x\" u8")]
    [InlineData("\"x\"/*gap*/u8")]
    [InlineData("\"x\"u8More")]
    [InlineData("'x'u8")]
    [InlineData("$\"x\"u8")]
    [InlineData("$\"x{1}\"u8")]
    public void Suffix_requires_the_correct_literal_and_adjacency(string expression)
    {
        var current = Oracle.Observe($"class C {{ void M() {{ var x = {expression}; }} }}", LanguageVersion.CSharp11);
        Assert.Contains(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("\"x\"u8is var _", SyntaxKind.IsKeyword)]
    [InlineData("@\"x\"U8is var _", SyntaxKind.IsKeyword)]
    [InlineData("\"x\"u8switch { _ => 1 }", SyntaxKind.SwitchKeyword)]
    public void An_adjacent_keyword_starts_a_separate_token_after_the_suffix(string expression, SyntaxKind keyword)
    {
        var current = Oracle.Observe($"class C {{ void M() {{ var x = {expression}; }} }}", LanguageVersion.CSharp11);
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var literal = Assert.Single(current.Tree.GetRoot().DescendantTokens(), t => t.IsKind(SyntaxKind.Utf8StringLiteralToken));
        var following = literal.GetNextToken();
        Assert.Equal(keyword, following.Kind());
        Assert.Equal(literal.Span.End, following.SpanStart);
    }

    [Fact]
    public void Binding_assigns_readonly_span_of_byte_to_the_literal()
    {
        var compilation = Oracle.Compile("""
            class C { System.ReadOnlySpan<byte> M() => "hi"u8; }
            """, LanguageVersion.CSharp11);
        var tree = compilation.SyntaxTrees.Single();
        var literal = Assert.Single(tree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>());
        var type = compilation.GetSemanticModel(tree).GetTypeInfo(literal).Type;
        Assert.Equal("System.ReadOnlySpan<byte>", type?.ToDisplayString());
    }

    [Fact]
    public void The_raw_suffix_has_its_own_roslyn_token_and_is_outside_the_quoted_slice()
    {
        const string source = """"
            class C { System.ReadOnlySpan<byte> M() => """raw"""u8; }
            """";
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantTokens(), t => t.IsKind(SyntaxKind.Utf8SingleLineRawStringLiteralToken));
    }
}
