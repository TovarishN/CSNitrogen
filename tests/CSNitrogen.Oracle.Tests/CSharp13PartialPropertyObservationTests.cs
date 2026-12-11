using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp13PartialPropertyObservationTests
{
    [Theory]
    [InlineData("partial class C { public partial int P { get; set; } public partial int P { get => 1; set {} } }")]
    [InlineData("partial class C { public partial int this[int i] { get; } public partial int this[int i] => i; }")]
    [InlineData("partial interface I { private partial int P { get; } private partial int P => 1; }")]
    public void Existing_member_nodes_and_partial_modifier_spans_match_roslyn(string source)
    {
        var before = Oracle.Compile(source, LanguageVersion.CSharp12);
        Assert.Contains(before.GetDiagnostics(), item => item.Id == "CS8703");
        var after = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.DoesNotContain(after.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);

        var expected = after.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<BasePropertyDeclarationSyntax>().OrderBy(node => node.SpanStart).ToArray();
        using var candidate = CSharpParser.Parse(new(source, "CSharp13", "partial-properties.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var actual = Enumerable.Range(0, tree.NodeCount)
            .Where(node => MemberDeclarationNode.Is(tree, node))
            .Select(node => MemberDeclarationNode.Create(tree, node))
            .OrderBy(node => node.Span.Start).ToArray();

        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < actual.Length; i++)
        {
            ParameterShapeAssert.Span(expected[i].Span, actual[i].Span);
            var expectedModifier = Assert.Single(expected[i].Modifiers, token => token.IsKind(SyntaxKind.PartialKeyword));
            var modifiers = actual[i].Modifiers;
            var actualModifier = Assert.Single(Enumerable.Range(0, modifiers.Count).Select(index => modifiers[index]),
                node => PartialPropertyModifierModifier.Is(tree, node.Index));
            ParameterShapeAssert.Span(expectedModifier.Span, actualModifier.Span);
            var expectedKind = expected[i] switch
            {
                PropertyDeclarationSyntax { ExpressionBody: not null } => "ExpressionBodiedProperty",
                IndexerDeclarationSyntax { ExpressionBody: not null } => "ExpressionBodiedIndexer",
                PropertyDeclarationSyntax => "PropertyDeclaration",
                _ => "IndexerDeclaration"
            };
            Assert.Equal(expectedKind, tree.Language!.GetKindName(tree.Kind(actual[i].Body.Index)));
        }
    }

    [Fact]
    public void Matching_partial_parts_requires_compiler_binding()
    {
        const string definition = "partial class C { public partial int P { get; } }";
        using var candidate = CSharpParser.Parse(new(definition, "CSharp13", "first.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var unmatched = Oracle.Compile(definition, LanguageVersion.CSharp13);
        Assert.Contains(unmatched.GetDiagnostics(), item => item.Id == "CS9248");
        var implementation = CSharpSyntaxTree.ParseText(
            "partial class C { public partial int P => 1; }", new CSharpParseOptions(LanguageVersion.CSharp13), "second.cs");
        Assert.DoesNotContain(unmatched.AddSyntaxTrees(implementation).GetDiagnostics(),
            item => item.Severity == DiagnosticSeverity.Error);
    }
}
