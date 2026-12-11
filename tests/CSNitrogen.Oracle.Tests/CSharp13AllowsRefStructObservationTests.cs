using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp13AllowsRefStructObservationTests
{
    [Fact]
    public void The_typed_span_and_language_version_boundary_match_roslyn()
    {
        const string source = "class C<T> where T : new(), allows /* trivia */ ref struct {}";
        var before = Oracle.Compile(source, LanguageVersion.CSharp12);
        Assert.Contains(before.GetDiagnostics(), item => item.Id == "CS9202");

        var after = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.DoesNotContain(after.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        var syntax = after.SyntaxTrees.Single();
        var expected = Assert.Single(syntax.GetRoot().DescendantNodes().OfType<AllowsConstraintClauseSyntax>());
        var refStruct = Assert.IsType<RefStructConstraintSyntax>(Assert.Single(expected.Constraints));
        var typeParameter = Assert.Single(syntax.GetRoot().DescendantNodes().OfType<TypeParameterSyntax>());
        var parameter = Assert.IsAssignableFrom<ITypeParameterSymbol>(after.GetSemanticModel(syntax).GetDeclaredSymbol(typeParameter));
        Assert.True(parameter.AllowsRefLikeType);

        using var candidate = CSharpParser.Parse(new(source, "CSharp13", "allows-ref-struct.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => AllowsRefStructConstraintConstraintExtension.Is(tree, node));
        var actual = AllowsRefStructConstraintConstraintExtension.Create(tree, index);
        ParameterShapeAssert.Span(expected.Span, actual.Span);
        ParameterShapeAssert.Span(expected.AllowsKeyword.Span, actual.Allows.Span);
        ParameterShapeAssert.Span(refStruct.RefKeyword.Span, actual.Ref.Span);
        ParameterShapeAssert.Span(refStruct.StructKeyword.Span, actual.Struct.Span);
    }

    [Theory]
    [InlineData("class, allows ref struct", "CS9243")]
    [InlineData("class?, allows ref struct", "CS9243")]
    [InlineData("allows ref struct, new()", "CS9242")]
    [InlineData("allows ref struct, allows ref struct", "CS9242")]
    [InlineData("new(), I, allows ref struct", "CS0401")]
    public void The_parser_rejects_source_local_constraint_conflicts(string constraint, string diagnostic)
    {
        string source = "interface I {} class C<T> where T : " + constraint + " {}";
        var oracle = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Contains(oracle.GetDiagnostics(), item => item.Id == diagnostic);
        using var candidate = CSharpParser.Parse(new(source, "CSharp13", "allows-ref-struct.cs", []));
        Assert.False(candidate.Accepted);
    }

    [Fact]
    public void The_compiler_checks_potential_boxing()
    {
        const string source = "class C { object M<T>(T value) where T : allows ref struct => value; }";
        var oracle = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Contains(oracle.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        using var candidate = CSharpParser.Parse(new(source, "CSharp13", "allows-ref-struct.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
    }
}
