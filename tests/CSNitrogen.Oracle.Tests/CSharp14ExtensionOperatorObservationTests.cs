using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14ExtensionOperatorObservationTests
{
    [Fact]
    public void Existing_static_nodes_and_new_instance_nodes_match_roslyn_spans()
    {
        const string source = """
            public struct S { public int X; }
            public static class E
            {
                extension(S)
                {
                    public static S operator +(S x,int y)=>x;
                    public static S operator checked +(S x,int y)=>x;
                }
                extension(ref S x)
                {
                    public void operator +=(int y){x.X+=y;}
                    public void operator checked +=(int y){x.X+=y;}
                }
            }
            class C { S M(S s){s += 1;return checked(s + 2);} }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp14);
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        Assert.True(emitted.Success, string.Join(" | ", emitted.Diagnostics));
        var expected = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<OperatorDeclarationSyntax>().OrderBy(node => node.SpanStart).ToArray();

        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "extension-operators.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var actual = Enumerable.Range(0, tree.NodeCount).Where(node => OperatorDeclarationNode.Is(tree, node) ||
            CheckedOperatorDeclarationNode.Is(tree, node) || InstanceOperatorDeclarationNode.Is(tree, node)).ToArray();
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < actual.Length; i++)
        {
            int index = actual[i];
            var (token, parameters) = tree.Language!.GetKindName(tree.Kind(index)) switch
            {
                "OperatorDeclaration" => Static(OperatorDeclarationNode.Create(tree, index)),
                "CheckedOperatorDeclaration" => Checked(CheckedOperatorDeclarationNode.Create(tree, index)),
                _ => Instance(InstanceOperatorDeclarationNode.Create(tree, index)),
            };
            ParameterShapeAssert.Span(expected[i].OperatorToken.Span, tree.Span(token));
            ParameterShapeAssert.Span(expected[i].ParameterList.Span, parameters.Span);
        }

        static (int, ParameterListNode) Static(OperatorDeclarationNode node) => (node.Operator.Index, node.Parameters);
        static (int, ParameterListNode) Checked(CheckedOperatorDeclarationNode node) => (node.Operator.Index, node.Parameters);
        static (int, ParameterListNode) Instance(InstanceOperatorDeclarationNode node) => (node.Operator.Index, node.Parameters);
    }

    [Theory]
    [InlineData("extension(S){private static S operator +(S x,int y)=>x;}", "CS0558")]
    [InlineData("extension(S){public static S operator *(S x)=>x;}", "CS1019")]
    [InlineData("extension(S){public static S operator +(ref S x,int y)=>x;}", "CS0631")]
    [InlineData("extension(ref S x){public void operator checked <<=(int y){}}", "CS9023")]
    public void Direct_declaration_restrictions_align_with_roslyn(string block, string diagnostic)
    {
        string source = "public struct S {} public static class E {" + block + "}";
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp14).GetDiagnostics(), issue => issue.Id == diagnostic);
        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "extension-operators.cs", []));
        Assert.False(candidate.Accepted);
    }

    [Theory]
    [InlineData("extension(S){public static C operator +(C x,int y)=>x;}", "CS9319")]
    [InlineData("extension(S){public static S operator checked +(S x,int y)=>x;}", "CS9025")]
    public void Receiver_type_identity_and_operator_pairing_require_binding(string block, string diagnostic)
    {
        string source = "public struct S {} public class C {} public static class E {" + block + "}";
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp14).GetDiagnostics(), issue => issue.Id == diagnostic);
        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "extension-operators.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
    }
}
