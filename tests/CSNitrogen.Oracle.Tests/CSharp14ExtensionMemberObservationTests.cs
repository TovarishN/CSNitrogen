using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14ExtensionMemberObservationTests
{
    [Theory]
    [InlineData("static class E { extension<T>(T[] a) where T:class {public T First()=>a[0]; public int Size=>a.Length;} }")]
    [InlineData("static class E { extension(ref readonly int value){public int Copy(){return value;}} }")]
    [InlineData("static class E { extension(string){public static int Size=>0;} }")]
    public void Typed_block_receiver_and_member_spans_match_roslyn(string source)
    {
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp13).GetDiagnostics(), issue => issue.Id == "CS9260");
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.DoesNotContain(compilation.GetDiagnostics(), issue => issue.Severity == DiagnosticSeverity.Error);
        var expected = Assert.Single(compilation.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<ExtensionBlockDeclarationSyntax>());
        var receiver = Assert.Single(Assert.Single(expected.ChildNodes().OfType<ParameterListSyntax>()).Parameters);

        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "extensions.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => ExtensionBlockNode.Is(tree, node));
        var actual = ExtensionBlockNode.Create(tree, index);
        ParameterShapeAssert.Span(expected.Span, actual.Span);
        ParameterShapeAssert.Span(receiver.Span, actual.Receiver.Span);
        ParameterShapeAssert.Span(receiver.Type!.Span, actual.Receiver.Type.Span);
        Assert.Equal(!receiver.Identifier.IsMissing && receiver.Identifier.RawKind != 0, actual.Receiver.Name.HasValue);
        if (actual.Receiver.Name.HasValue)
            ParameterShapeAssert.Span(receiver.Identifier.Span, actual.Receiver.Name.Value.Span);
        Assert.Equal(expected.Members.Count, actual.Members.Count);
        for (int i = 0; i < actual.Members.Count; i++)
            ParameterShapeAssert.Span(expected.Members[i].Span, actual.Members[i].Span);
    }

    [Theory]
    [InlineData("class C { static class E { extension(string s){public int M()=>0;} } }", "CS9283")]
    [InlineData("static class E { extension(string){public int M()=>0;} }", "CS9303")]
    [InlineData("static class E { extension(string s){public int P{get=>0;init{}}} }", "CS9304")]
    [InlineData("static class E { extension(string s){public int P{get;set;}} }", "CS9282")]
    public void Single_declaration_errors_match_roslyn(string source, string diagnostic)
    {
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp14).GetDiagnostics(), issue => issue.Id == diagnostic);
        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "extensions.cs", []));
        Assert.False(candidate.Accepted);
    }

    [Fact]
    public void Extension_lookup_and_receiver_inference_are_compiler_work()
    {
        const string source = """
            static class E
            {
                extension<T>(T[] values)
                {
                    public T Head() => values[0];
                    public int Count => values.Length;
                }
            }
            class C
            {
                string Value(string[] values) => values.Head();
                int Size(int[] values) => values.Count;
            }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp14);
        using var image = new MemoryStream();
        Assert.True(compilation.Emit(image).Success);

        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "extensions.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
    }
}
