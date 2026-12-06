using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11InterpolationNewlineObservationTests
{
    [Theory]
    [InlineData("$\"{x +\n1}\"")]
    [InlineData("$\"{x +\r\n1}\"")]
    [InlineData("$\"{x +\r1}\"")]
    [InlineData("$\"{x +\u00851}\"")]
    [InlineData("$\"{x +\u20281}\"")]
    [InlineData("$\"{x +\u20291}\"")]
    [InlineData("$\"{x // }\n + 1}\"")]
    [InlineData("$\"{x /* }\n */ + 1}\"")]
    [InlineData("$\"{x,\n5:#0}\"")]
    [InlineData("$\"{@$\"nested\n{x}\"}\"")]
    public void Regular_multiline_holes_compile_from_csharp11(string expression)
    {
        string source = $"class C {{ string M(int x) => {expression}; }}";
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(before.CompilationDiagnostics,
            d => d.Id == "CS8967" && d.Severity == DiagnosticSeverity.Error);

        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var interpolated = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<InterpolatedStringExpressionSyntax>(),
            node => node.StringStartToken.Text == "$\"");
        Assert.Single(interpolated.Contents.OfType<InterpolationSyntax>());
    }

    [Theory]
    [InlineData("$\"head\n{x}\"")]
    [InlineData("$\"{x}tail\n\"")]
    [InlineData("$\"{x:#0\n00}\"")]
    public void Regular_text_and_format_specifiers_still_have_newline_syntax_errors(string expression)
    {
        var result = Oracle.Observe($"class C {{ string M(int x) => {expression}; }}", LanguageVersion.CSharp11);
        Assert.Contains(result.SyntaxDiagnostics, diagnostic => diagnostic.Id is "CS1010" or "CS1039");
    }
}
