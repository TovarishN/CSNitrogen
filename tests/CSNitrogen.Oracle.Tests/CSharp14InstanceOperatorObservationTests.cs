using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14InstanceOperatorObservationTests
{
    [Fact]
    public void Static_instance_and_explicit_operator_tokens_match_roslyn()
    {
        const string source = """
            public interface I { void operator ++(); }
            public class C : I
            {
                public static C operator ++(C c) => c;
                void I.operator ++() {}
                public void operator +=(int x) {}
                public void operator checked +=(int x) {}
            }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.DoesNotContain(compilation.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        var expected = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<OperatorDeclarationSyntax>().OrderBy(node => node.SpanStart).ToArray();

        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "instance-operators.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var actual = Enumerable.Range(0, tree.NodeCount)
            .Where(node => InstanceOperatorDeclarationNode.Is(tree, node) ||
                ExplicitInterfaceInstanceOperatorDeclarationNode.Is(tree, node) || OperatorDeclarationNode.Is(tree, node))
            .OrderBy(node => tree.Span(node).Start).ToArray();
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < actual.Length; i++)
        {
            int index = actual[i];
            int token = tree.Language!.GetKindName(tree.Kind(index)) switch
            {
                "ExplicitInterfaceInstanceOperatorDeclaration" => ExplicitInterfaceInstanceOperatorDeclarationNode.Create(tree, index).Operator.Index,
                "InstanceOperatorDeclaration" => InstanceOperatorDeclarationNode.Create(tree, index).Operator.Index,
                _ => OperatorDeclarationNode.Create(tree, index).Operator.Index,
            };
            ParameterShapeAssert.Span(expected[i].OperatorToken.Span, tree.Span(token));
        }
    }

    [Fact]
    public void The_compiler_selects_instance_or_static_increment_based_on_use()
    {
        const string source = """
            class C { public static C operator ++(C c)=>c; public void operator ++() {} }
            class Use { void M(C c) { c++; var old = c++; } }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp14);
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        Assert.True(emitted.Success, string.Join(" | ", emitted.Diagnostics));
        var tree = compilation.SyntaxTrees.Single();
        var model = compilation.GetSemanticModel(tree);
        var increments = tree.GetRoot().DescendantNodes().OfType<PostfixUnaryExpressionSyntax>().ToArray();
        Assert.Equal(2, increments.Length);
        Assert.False(Assert.IsAssignableFrom<IMethodSymbol>(model.GetSymbolInfo(increments[0]).Symbol).IsStatic);
        Assert.True(Assert.IsAssignableFrom<IMethodSymbol>(model.GetSymbolInfo(increments[1]).Symbol).IsStatic);
    }

    [Theory]
    [InlineData("class C { public void operator +=() {} }", "CS9313")]
    [InlineData("class C { public static void operator ++() {} }", "CS0106")]
    [InlineData("class C { public void operator +=(ref readonly int n) {} }", "CS0631")]
    public void Local_declaration_rules_align_with_roslyn(string source, string diagnostic)
    {
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp14).GetDiagnostics(), issue => issue.Id == diagnostic);
        using var parsed = CSharpParser.Parse(new(source, "CSharp14", "instance-operators.cs", []));
        Assert.False(parsed.Accepted);
    }
}
