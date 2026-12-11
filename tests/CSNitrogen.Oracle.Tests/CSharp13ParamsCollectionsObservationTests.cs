using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp13ParamsCollectionsObservationTests
{
    [Theory]
    [InlineData("using Values = int[]; class C { void M(params Values values) {} }", false, false, null)]
    [InlineData("class C { void M(params System.ReadOnlySpan<int> values) {} }", false, false, "CS9202")]
    [InlineData("class C { void M(params scoped System.ReadOnlySpan<int> values) {} }", true, false, "CS9202")]
    [InlineData("class C { void M() { var f = (params scoped System.ReadOnlySpan<int> values) => 0; } }", true, true, "CS9202")]
    public void Typed_parameter_spans_and_compiler_version_boundary_match(
        string source, bool scoped, bool lambda, string? priorError)
    {
        var before = Oracle.Compile(source, LanguageVersion.CSharp12);
        var priorErrors = before.GetDiagnostics().Where(issue => issue.Severity == DiagnosticSeverity.Error);
        if (priorError is null)
            Assert.Empty(priorErrors);
        else
            Assert.Equal(priorError, Assert.Single(priorErrors).Id);

        var after = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.DoesNotContain(after.GetDiagnostics(), issue => issue.Severity == DiagnosticSeverity.Error);
        var expected = Assert.Single(after.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType<ParameterSyntax>(),
            parameter => parameter.Modifiers.Any(SyntaxKind.ParamsKeyword));

        using var prior = CSharpParser.Parse(new(source, "CSharp12", "params-collections.cs", []));
        Assert.Equal(!scoped, prior.Accepted);
        using var candidate = CSharpParser.Parse(new(source, "CSharp13", "params-collections.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        if (scoped)
        {
            var index = Assert.Single(nodes, node => ScopedParamsParameterNode.Is(tree, node));
            var actual = ScopedParamsParameterNode.Create(tree, index);
            ParameterShapeAssert.Span(expected.Span, actual.Span);
            ParameterShapeAssert.Span(expected.Type!.Span, actual.Type.Span);
            ParameterShapeAssert.Span(expected.Identifier.Span, actual.Name.Span);
            ParameterShapeAssert.Span(expected.Modifiers.Single(token => token.IsKind(SyntaxKind.ParamsKeyword)).Span,
                actual.Keyword.Span);
            ParameterShapeAssert.Span(expected.Modifiers.Single(token => token.IsKind(SyntaxKind.ScopedKeyword)).Span,
                actual.Scope.Span);

            if (lambda)
                Assert.Single(nodes, node => ScopedLambdaParamsParameterAdditionalLambdaParams.Is(tree, node));
        }
        else
        {
            var index = Assert.Single(nodes, node => NamedParamsParameterAdditionalParameterArray.Is(tree, node));
            var actual = NamedParamsParameterAdditionalParameterArray.Create(tree, index);
            ParameterShapeAssert.Span(expected.Span, actual.Span);
            ParameterShapeAssert.Span(expected.Type!.Span, actual.Type.Span);
            ParameterShapeAssert.Span(expected.Identifier.Span, actual.Name.Span);
        }
    }

    [Theory]
    [InlineData("class C { void M(params scoped System.Collections.Generic.List<int> values) {} }", "CS9048")]
    [InlineData("class C { void M(params Unknown values) {} }", "CS0246")]
    public void Eligibility_of_a_named_type_requires_binding(string source, string diagnostic)
    {
        using var candidate = CSharpParser.Parse(new(source, "CSharp13", "params-collections.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Contains(compilation.GetDiagnostics(), issue => issue.Id == diagnostic);
    }
}
