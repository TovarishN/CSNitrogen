using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8VerbatimInterpolationObservationTests
{
    [Theory]
    [InlineData("@$\"text without holes\"")]
    [InlineData("@$\"head\n#if literal\n{x,5:#0}\n#endif\nend\"")]
    [InlineData("""$"outer {@$"{ "#endif" }"}" """)]
    public void The_alternate_prefix_compiles_from_csharp8(string expression)
    {
        string source = $"class C {{ string M(int x) => {expression}; }}";
        var before = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8401");

        var after = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var alternate = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<InterpolatedStringExpressionSyntax>(),
            node => node.StringStartToken.Text == "@$\"");
        Assert.StartsWith("@$\"", alternate.ToString());
    }

    [Theory]
    [InlineData("$\"{x\n+1}\"", false)]
    [InlineData("@$\"{x\n+1}\"", true)]
    public void Only_the_verbatim_hole_can_cross_lines_before_csharp11(string expression, bool available)
    {
        string source = $"class C {{ string M(int x) => {expression}; }}";
        var before = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.Equal(!available, before.CompilationDiagnostics.Any(d => d.Id == "CS8967"));
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

}
