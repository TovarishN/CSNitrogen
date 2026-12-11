using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp13EscapeSequenceObservationTests
{
    [Theory]
    [InlineData("'\\e'", "\u001b")]
    [InlineData("\"before\\e\\eafter\"", "before\u001b\u001bafter")]
    [InlineData("\"a\\e\"u8", "a\u001b")]
    [InlineData("\"a\\e\"U8", "a\u001b")]
    public void Literal_spans_and_compiler_values_match(string expression, string expectedValue)
    {
        string source = Source(expression);
        var oracle = ObserveValid(source);
        var literal = Assert.Single(oracle.Tree.GetRoot().DescendantNodes().OfType<LiteralExpressionSyntax>());
        Assert.Equal(expectedValue, literal.Token.ValueText);
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => EscapeLiteralExpressionExpression.Is(tree, node) || EscapeUtf8StringExpressionExpression.Is(tree, node));
        var span = EscapeLiteralExpressionExpression.Is(tree, index)
            ? EscapeLiteralExpressionExpression.Create(tree, index).Value.Span
            : EscapeUtf8StringExpressionExpression.Create(tree, index).Value.Span;
        ParameterShapeAssert.Span(literal.Token.Span, span);
    }

    [Theory]
    [InlineData("$\"a\\e\"")]
    [InlineData("$\"a\\e{x}\"")]
    [InlineData("$\"{x}\\e{x}\"")]
    [InlineData("$\"{x}\\e\"")]
    [InlineData("$\"{x,4:a\\e}\"")]
    [InlineData("$\"{x:\\e}}}\"")]
    [InlineData("$\"\\e{x:abc}}}x\"")]
    [InlineData("$\"{x:\\x7BA\\e}\"")]
    [InlineData("$\"{x:\\e\\\\u0020}\"")]
    [InlineData("$\"\\e{(x > 0 ? 1 : 2)}\"")]
    [InlineData("$\"\\e{x:abc}{x:ab\\e}{x}\\e\"")]
    public void Interpolated_literals_keep_expression_and_authored_format_spans(string expression)
    {
        string source = Source(expression);
        var oracle = ObserveValid(source);
        var expected = Assert.Single(oracle.Tree.GetRoot().DescendantNodes().OfType<InterpolatedStringExpressionSyntax>());
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => EscapeInterpolatedStringExpression.Is(tree, node) || EscapeInterpolatedTextExpression.Is(tree, node));
        ParameterShapeAssert.Span(expected.Span, tree.Span(index));
        if (EscapeInterpolatedStringExpression.Is(tree, index))
        {
            var actual = EscapeInterpolatedStringExpression.Create(tree, index);
            var holes = expected.Contents.OfType<InterpolationSyntax>().ToArray();
            Assert.Equal(holes.Length, actual.Holes.Count);
            for (int i = 0; i < holes.Length; i++)
            {
                var item = actual.Holes[i];
                ParameterShapeAssert.Span(holes[i].Expression.Span, item.Expression.Span);
                Assert.Equal(holes[i].FormatClause is not null, item.Format.HasValue);
                if (item.Format.HasValue)
                    ParameterShapeAssert.Span(holes[i].FormatClause!.Span, item.Format.Value.Span);
            }
        }
        else
        {
            var text = Assert.Single(expected.Contents.OfType<InterpolatedStringTextSyntax>());
            Assert.Contains('\u001b', text.TextToken.ValueText);
        }
    }

    [Theory]
    [InlineData("(System.String)\"\\e\"")]
    [InlineData("(System.Char)'\\e'")]
    [InlineData("(System.ReadOnlySpan<byte>)\"\\e\"u8")]
    [InlineData("(System.String)$\"\\e{x}\"")]
    public void Escapes_can_follow_a_named_cast(string expression)
    {
        string source = Source(expression);
        ObserveValid(source);
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        Assert.Single(Enumerable.Range(0, tree.NodeCount), node => CastExpressionExpression.Is(tree, node));
    }

    [Theory]
    [InlineData("\"\\E\"", "CS1009")]
    [InlineData("'\\ea'", "CS1012")]
    [InlineData("\"\\e\\q\"", "CS1009")]
    [InlineData("$\"{x > 0 ? 1 : 2:\\e}\"", "CS8361")]
    [InlineData("$\"{x:\\e{{}\"", "CS1056")]
    [InlineData("$\"{x:\\e\n}\"", "CS1010")]
    [InlineData("$\"{x:\\u007b\\e}\"", "CS8087")]
    [InlineData("$\"{x:\\U0000007D\\e}\"", "CS8087")]
    [InlineData("$\"{x:\\x007BA\\e}\"", "CS8087")]
    [InlineData("$\"{x:\\x7B_\\e}\"", "CS8087")]
    [InlineData("$\"\\e\\u007B\"", "CS8087")]
    [InlineData("$\"\\x7B\\e{x}\"", "CS8087")]
    [InlineData("$\"{x:\\e }\"", "CS8088")]
    [InlineData("$\"{x:\\e\\t}\"", "CS8088")]
    [InlineData("$\"{x:\\e\\u0020}\"", "CS8088")]
    [InlineData("$\"{x:\\e\\uFEFF}\"", "CS8088")]
    public void Invalid_escapes_remain_errors_in_roslyn_and_csnitrogen(string expression, string diagnostic)
    {
        string source = Source(expression);
        var oracle = Oracle.Observe(source, LanguageVersion.CSharp13);
        Assert.Contains(oracle.CompilationDiagnostics,
            item => item.Id == diagnostic && item.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.False(candidate.Accepted);
    }

    private static Observation ObserveValid(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp12);
        Assert.Contains(before.CompilationDiagnostics,
            item => item.Id == "CS9202" && item.Severity == DiagnosticSeverity.Error);
        var after = Oracle.Observe(source, LanguageVersion.CSharp13);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, item => item.Severity == DiagnosticSeverity.Error);
        return after;
    }

    private static string Source(string expression) => $"class C {{ void M(int x) {{ var v = {expression}; }} }}";

    private static ParseDocument Parse(string source) => CSharpParser.Parse(new(source, "CSharp13", "escape.cs", []));
}
