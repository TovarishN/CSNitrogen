using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14UnboundNameofObservationTests
{
    private const string Declarations = "using G=System.Collections.Generic; "
        + "class A<T> { public T P; public class B<U> { public U Q; } public void M<U>() {} } "
        + "namespace N { class A<T> { public T P; } } ";

    [Theory]
    [InlineData("nameof(A<>)", "A")]
    [InlineData("nameof(G.Dictionary<,>)", "Dictionary")]
    [InlineData("nameof(global::N.A<>.P)", "P")]
    [InlineData("nameof(global::A<int>.B<>)", "B")]
    [InlineData("nameof(A<>.P.ToString)", "ToString")]
    [InlineData("nameof(A<>.B<int>)", "B")]
    [InlineData("nameof(A<>.B<>.Q)", "Q")]
    public void Omitted_arity_and_spans_match_Roslyn(string expression, string value)
    {
        string source = Declarations + $"class C {{ string S = {expression}; }}";
        var older = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Contains(older.GetDiagnostics(), diagnostic => diagnostic.Id == "CS9260");
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.DoesNotContain(compiler.GetDiagnostics(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var compilerTree = compiler.SyntaxTrees.Single();
        var initializer = compilerTree.GetRoot().DescendantNodes().OfType<EqualsValueClauseSyntax>().Last().Value;
        var constant = compiler.GetSemanticModel(compilerTree).GetConstantValue(initializer);
        Assert.True(constant.HasValue);
        Assert.Equal(value, constant.Value);
        var expected = initializer.DescendantNodes().OfType<GenericNameSyntax>().Where(name => name.IsUnboundGenericName)
            .Select(name => (name.Span.Start, name.Span.Length, name.Arity));

        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var tree = document.Tree;
        var actual = Enumerable.Range(0, tree.NodeCount).Where(node => UnboundPartNode.Is(tree, node))
            .Select(node => (tree.Span(node).Start, tree.Span(node).Length, UnboundPartNode.Create(tree, node).Commas.Count + 1));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("nameof(global::A<>)", "CS8083")]
    [InlineData("nameof(global::A<>.P)", "CS7003")]
    [InlineData("nameof(A<A<>>)", "CS7003")]
    [InlineData("nameof(A<int,>)", "CS1031")]
    public void Alias_and_argument_position_restrictions_match_Roslyn(string expression, string diagnosticId)
    {
        string source = Declarations + $"class C {{ string S = {expression}; }}";
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.Contains(compiler.GetDiagnostics(), diagnostic => diagnostic.Id == diagnosticId);
        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.False(document.Accepted);
    }

    [Fact]
    public void Generic_method_lookup_remains_a_compiler_check()
    {
        const string source = Declarations + "class C { string S = nameof(A<>.M<>); }";
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.Contains(compiler.GetDiagnostics(), diagnostic => diagnostic.Id == "CS0305");
        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        Assert.Equal(2, Enumerable.Range(0, document.Tree.NodeCount).Count(node => UnboundPartNode.Is(document.Tree, node)));
    }
}
