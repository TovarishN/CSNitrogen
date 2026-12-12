using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14ImplicitLambdaModifierObservationTests
{
    [Theory]
    [InlineData("ref int x", "(ref x) => x", "CS9260")]
    [InlineData("in int x", "static (in x) => x", "CS9260")]
    [InlineData("int text, out int result", "(text, out result) => result = text", "CS9260")]
    [InlineData("ref readonly int x", "(ref readonly x) => x", "CS9260")]
    [InlineData("scoped ref readonly int x", "(scoped ref readonly x) => x", "CS9260")]
    [InlineData("scoped System.ReadOnlySpan<int> x", "(scoped x) => x.Length", "CS0246")]
    [InlineData("ref int x", "([A] ref x) => x", "CS9260")]
    public void Released_version_and_modifier_spans_match_Roslyn(string signature, string expression, string olderError)
    {
        string source = $"class AAttribute : System.Attribute {{}} delegate int D({signature}); class C {{ D F = {expression}; }}";
        var older = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Contains(older.GetDiagnostics(), diagnostic => diagnostic.Id == olderError);
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.DoesNotContain(compiler.GetDiagnostics(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        var lambda = Assert.Single(compiler.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>());
        Assert.All(lambda.ParameterList.Parameters, parameter => Assert.Null(parameter.Type));
        var expected = lambda.ParameterList.Parameters.Where(parameter => parameter.Modifiers.Count > 0)
            .Select(parameter => (parameter.Span.Start, parameter.Identifier.Span.Start, parameter.Identifier.Text));

        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var tree = document.Tree;
        var actual = Enumerable.Range(0, tree.NodeCount).Where(node => ModifiedImplicitLambdaParameterNode.Is(tree, node))
            .Select(node => ModifiedImplicitLambdaParameterNode.Create(tree, node))
            .Select(parameter => (tree.Span(parameter.Index).Start, tree.Span(parameter.Name.Index).Start, tree.GetText(parameter.Name.Index).ToString()));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("delegate int D(params int[] x); class C { D F = (params x) => x.Length; }", "CS9272")]
    [InlineData("delegate int D(params scoped System.ReadOnlySpan<int> x); class C { D F = (params scoped x) => x.Length; }", "CS9272")]
    [InlineData("delegate int D(ref int x, int y); class C { D F = (ref int x, y) => x; }", "CS0748")]
    [InlineData("delegate int D(ref int x); class C { D F = (ref x = 0) => x; }", "CS9098")]
    [InlineData("delegate System.Threading.Tasks.Task<int> D(ref int x); class C { D F = static async (ref x) => x; }", "CS1988")]
    [InlineData("delegate int D(int x); class C { D F = (scoped) => scoped; }", "CS1001")]
    public void Released_restrictions_match_Roslyn(string source, string diagnosticId)
    {
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.Contains(compiler.GetDiagnostics(), diagnostic => diagnostic.Id == diagnosticId);
        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.False(document.Accepted);
    }
}
