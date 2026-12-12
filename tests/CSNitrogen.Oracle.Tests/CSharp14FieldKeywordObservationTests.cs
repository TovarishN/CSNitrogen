using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14FieldKeywordObservationTests
{
    [Theory]
    [InlineData("class C { int P => field; }")]
    [InlineData("class C { int P {get=>field;set=>field=value;} = 1; }")]
    [InlineData("class C { int field; int P=>this.field + @field + field; }")]
    [InlineData("class C { int P {get{int F()=>field;System.Func<int> f=()=>field;return F()+f();}} }")]
    [InlineData("class A:System.Attribute { public A(int p){} } class C { int P{[A(field)] get=>1;} }")]
    [InlineData("class C { string P=>nameof(field); }")]
    [InlineData("class C { object P=>nameof(field.ToString); }")]
    public void Typed_field_expressions_have_the_same_spans_as_roslyn(string source)
    {
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp14);
        var expected = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<FieldExpressionSyntax>().OrderBy(node => node.SpanStart).ToArray();
        Assert.NotEmpty(expected);
        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "field-keyword.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var actual = Enumerable.Range(0, tree.NodeCount)
            .Where(node => BackingFieldExpressionExpression.Is(tree, node)).OrderBy(node => tree.Span(node).Start).ToArray();
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < actual.Length; i++)
            ParameterShapeAssert.Span(expected[i].Span, tree.Span(actual[i]));
    }

    [Theory]
    [InlineData("class C { int P{get=>1;set;} = 1; }")]
    [InlineData("class C { int P{get;set=>field=value;} = 1; }")]
    public void Mixed_accessors_compile_from_csharp14(string source)
    {
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp13).GetDiagnostics(), issue => issue.Id == "CS9260");
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp14);
        using var image = new MemoryStream();
        var emitted = compilation.Emit(image);
        Assert.True(emitted.Success, string.Join(" | ", emitted.Diagnostics));
    }

    [Theory]
    [InlineData("class C { int P{get=>1;} = 1; }", "CS8050")]
    [InlineData("class C { int P{get{int field=1;return field;}} }", "CS9273")]
    [InlineData("interface I { int P=>field; }", "CS0525")]
    [InlineData("class C { ref int P=>ref field; }", "CS8145")]
    public void Direct_source_restrictions_match_roslyn(string source, string error)
    {
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp14).GetDiagnostics(), diagnostic => diagnostic.Id == error);
        using var candidate = CSharpParser.Parse(new(source, "CSharp14", "field-keyword.cs", []));
        Assert.False(candidate.Accepted);
    }
}
