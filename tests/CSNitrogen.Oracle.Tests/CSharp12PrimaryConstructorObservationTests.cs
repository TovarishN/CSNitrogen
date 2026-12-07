using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp12PrimaryConstructorObservationTests
{
    [Fact]
    public void Class_base_call_spans_match_roslyn()
    {
        const string source = "class B<T>(T value); interface I; interface J {} "
            + "class C<T>(T x) : B<T>(x), I, J where T : class { public T X => x; }";
        var oracle = ObserveValid(source);
        var expected = oracle.Members.OfType<ClassDeclarationSyntax>().Last();
        var expectedBase = Assert.IsType<PrimaryConstructorBaseTypeSyntax>(expected.BaseList!.Types[0]);

        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var declaration = candidate.Classes.Last();
        Assert.Equal("C", candidate.Tree.GetText(declaration.Name.Index).ToString());
        Assert.False(declaration.Bases.HasValue);
        Assert.Equal(expected.Members.Count, declaration.Members.Count);
        Assert.True(declaration.Constraints.HasValue);

        var header = PrimaryClassConstructorClassPrimaryConstructor.Create(candidate.Tree, declaration.PrimaryConstructor.Value.Index);
        ParameterShapeAssert.Span(expected.ParameterList!.Span, header.Parameters.Span);
        var call = header.BaseCall.Value;
        ParameterShapeAssert.Span(expected.BaseList.Span, call.Span);
        ParameterShapeAssert.Span(expectedBase.Type.Span, call.Type.Span);
        ParameterShapeAssert.Span(expectedBase.ArgumentList.Span, call.Arguments.Span);

        var interfaces = call.Interfaces.Value.Types;
        Assert.Equal(2, interfaces.Count);
        for (int i = 0; i < interfaces.Count; i++)
            ParameterShapeAssert.Span(expected.BaseList.Types[i + 1].Span, interfaces[i].Span);
    }

    [Fact]
    public void A_struct_primary_constructor_owns_initializers_and_keeps_members()
    {
        const string source = "interface I; readonly struct S(ref int x) : I { private readonly int _x = x; }";
        var oracle = ObserveValid(source);
        var expected = Assert.Single(oracle.Members.OfType<StructDeclarationSyntax>());
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => StructDeclarationNode.Is(tree, node));
        var declaration = StructDeclarationNode.Create(tree, index);
        var header = PrimaryStructConstructorStructPrimaryConstructor.Create(tree, declaration.PrimaryConstructor.Value.Index);
        ParameterShapeAssert.Span(expected.ParameterList!.Span, header.Parameters.Span);
        ParameterShapeAssert.Span(expected.BaseList!.Span, declaration.Bases.Value.Span);
        Assert.Equal(expected.Members.Count, declaration.Members.Count);

        var parameter = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => FixedParameterNode.Is(tree, node));
        ParameterShapeAssert.Span(expected.ParameterList.Parameters[0].Span, FixedParameterNode.Create(tree, parameter).Span);
    }

    [Theory]
    [InlineData("[method: A] class C(int x); class A : System.Attribute;")]
    [InlineData("class C; struct S; interface I; enum E : short;")]
    [InlineData("class C(int x) { static C() {} C() : this(0) {} }")]
    [InlineData("struct S(int x) { public S() : this(0) {} }")]
    [InlineData("struct S() { public S(string text) : this() {} }")]
    [InlineData("struct S(int x) { public S(string text) : this() {} public S() : this(0) {} }")]
    [InlineData("class Outer { class C(int x); struct S(int y); interface I; enum E; }")]
    [InlineData("partial class C(int x); partial class C { int X => x; }")]
    [InlineData("file class C(int x);")]
    public void Valid_forms_agree_with_roslyn(string source)
    {
        ObserveValid(source);
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
    }

    [Theory]
    [InlineData("static class C(int x);", "CS0710")]
    [InlineData("class C(int x) { C() {} }", "CS8862")]
    [InlineData("class C(int x) { C() : base() {} }", "CS8862")]
    [InlineData("struct S(int x) { public S() {} }", "CS8862")]
    [InlineData("struct S(int x) { public S(string text) : this() {} }", "CS8982")]
    [InlineData("struct S(int x = 1) { public S(string text) : this() {} }", "CS8982")]
    [InlineData("class B(int x); class C : B(0);", "CS8861")]
    [InlineData("interface I; struct S(int x) : I(x);", "CS8861")]
    [InlineData("interface I(int x);", "CS9122")]
    [InlineData("namespace N { class C;; }", "CS1022")]
    [InlineData("class C { int x; ;", "CS1513")]
    public void Invalid_forms_agree_with_roslyn(string source, string diagnosticId)
    {
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp12).GetDiagnostics(),
            diagnostic => diagnostic.Id == diagnosticId && diagnostic.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.False(candidate.Accepted);
    }

    private static CompilationUnitSyntax ObserveValid(string source)
    {
        Assert.Contains(Oracle.Compile(source, LanguageVersion.CSharp11).GetDiagnostics(),
            diagnostic => diagnostic.Id == "CS9058");
        var oracle = Oracle.Compile(source, LanguageVersion.CSharp12);
        Assert.DoesNotContain(oracle.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        return (CompilationUnitSyntax)oracle.SyntaxTrees.Single().GetRoot();
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp12", "primary-constructors.cs", []));
}
