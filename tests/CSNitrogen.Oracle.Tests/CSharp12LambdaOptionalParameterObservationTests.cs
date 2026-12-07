using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp12LambdaOptionalParameterObservationTests
{
    [Theory]
    [InlineData("(int x = 1) => x")]
    [InlineData("(int x, int y = 2, string s = null) => x + y")]
    [InlineData("([A] int x = 1, [A] params int[] xs) => x + xs.Length")]
    [InlineData("static int (int x = 1) => x")]
    [InlineData("async (int x = 1) => await System.Threading.Tasks.Task.FromResult(x)")]
    [InlineData("(in int x = 1) => x")]
    [InlineData("(ref readonly int x = 1) => x")]
    [InlineData("(params int[][,] xs) => xs.Length")]
    [InlineData("(params int[,]?[] xs) => xs.Length")]
    [InlineData("(params int[]?[,]?[]? xs) => xs?.Length")]
    [InlineData("([A] params string?[]? xs) => xs?.Length")]
    [InlineData("([A] params string?[][,]? xs) => xs?.Length")]
    public void Typed_parameter_spans_match_roslyn(string expression)
    {
        var source = Source(expression);
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp11).GetDiagnostics(), diagnostic => diagnostic.Id == "CS9058");
        var oracle = Oracle.Compile(source, LanguageVersion.CSharp12);
        Assert.DoesNotContain(oracle.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        var expected = Assert.Single(oracle.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<ParenthesizedLambdaExpressionSyntax>()).ParameterList;

        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => OptionalLambdaSignatureAttributedLambdaSignature.Is(tree, node));
        var actual = OptionalLambdaSignatureAttributedLambdaSignature.Create(tree, index);
        ParameterShapeAssert.Span(expected.Span, actual.Span);
        Assert.Equal(expected.Parameters.Count, actual.Items.Count);
        for (int i = 0; i < actual.Items.Count; i++)
        {
            var parameter = expected.Parameters[i];
            var item = actual.Items[i];
            ParameterShapeAssert.Span(parameter.Span, item.Span);
            if (parameter.Default is { } expectedDefault)
            {
                Assert.True(OptionalLambdaParameterNode.Is(tree, item.Index));
                var optional = OptionalLambdaParameterNode.Create(tree, item.Index);
                ParameterShapeAssert.Span(parameter.Identifier.Span, optional.Parameter.Parameter.Name.Span);
                var value = DefaultValueParameterDefault.Create(tree, optional.Default.Index);
                ParameterShapeAssert.Span(expectedDefault.Span, value.Span);
                ParameterShapeAssert.Span(expectedDefault.Value.Span, value.Value.Span);
            }
            else if (parameter.Modifiers.Any(SyntaxKind.ParamsKeyword))
            {
                Assert.True(LambdaParameterArrayNode.Is(tree, item.Index));
                var array = LambdaParameterArrayNode.Create(tree, item.Index);
                ParameterShapeAssert.Span(parameter.Type!.Span, array.Type.Span);
                ParameterShapeAssert.Span(parameter.Identifier.Span, array.Name.Span);
            }
            else
            {
                Assert.True(AttributedExplicitParameterNode.Is(tree, item.Index));
                var explicitParameter = AttributedExplicitParameterNode.Create(tree, item.Index);
                ParameterShapeAssert.Span(parameter.Identifier.Span, explicitParameter.Parameter.Name.Span);
            }
        }
    }

    [Theory]
    [InlineData("(int x = 1, int y) => x + y", "CS1737")]
    [InlineData("(ref int x = 1) => x", "CS1741")]
    [InlineData("(out int x = 1) => x = 1", "CS1741")]
    [InlineData("(x = 1) => x", "CS9098")]
    [InlineData("(params int[,][] xs) => xs.Length", "CS0225")]
    [InlineData("(params string?[,]? xs) => xs?.Length", "CS0225")]
    [InlineData("(params int[]?[,] xs) => xs.Length", "CS0225")]
    [InlineData("(params int[][,,]?[,,,] xs) => xs.Length", "CS0225")]
    [InlineData("(params int x) => x", "CS0225")]
    [InlineData("(params int[] xs, int n) => n", "CS0231")]
    [InlineData("(params int[] xs = null) => 0", "CS1751")]
    [InlineData("delegate(int x = 1) { return x; }", "CS1065")]
    [InlineData("delegate(params int[] xs) { return xs.Length; }", "CS1670")]
    public void Invalid_signatures_agree_with_roslyn(string expression, string diagnosticId)
    {
        var source = Source(expression);
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp12).GetDiagnostics(),
            diagnostic => diagnostic.Id == diagnosticId && diagnostic.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.False(candidate.Accepted);
    }

    [Fact]
    public void Named_params_type_can_resolve_to_an_array_alias()
    {
        var source = "using Vec = int[]; " + Source("(params Vec xs) => xs.Length");
        Assert.DoesNotContain(Oracle.Compile(source, LanguageVersion.CSharp12).GetDiagnostics(),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => LambdaParameterArrayNode.Is(tree, node));
        Assert.Equal("Vec", tree.GetText(LambdaParameterArrayNode.Create(tree, index).Type.Index).ToString());
    }

    [Fact]
    public void Escaped_identifier_starting_with_params_keeps_the_ordinary_signature()
    {
        var source = Source(@"(params\u0054[] xs) => xs.Length") + " struct paramsT {}";
        Assert.DoesNotContain(Oracle.Compile(source, LanguageVersion.CSharp12).GetDiagnostics(),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        Assert.Single(Enumerable.Range(0, tree.NodeCount), node => LambdaExplicitSignatureNode.Is(tree, node));
        Assert.DoesNotContain(Enumerable.Range(0, tree.NodeCount),
            node => OptionalLambdaSignatureAttributedLambdaSignature.Is(tree, node));
    }

    private static string Source(string expression) =>
        $"class C {{ void M() {{ var f = {expression}; }} }} class A : System.Attribute {{}}";

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp12", "lambda-defaults.cs", []));
}
