using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nitrogen;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp13InitializerIndexBindingTests
{
    private const string Indexed = "class C { public int Length => 4; public int this[int i] { get => 0; set {} } ";
    private const string ExplicitIndex = "class C { public int this[System.Index i] { get => 0; set {} } ";

    [Theory]
    [InlineData("class C { public int[] Buffer { get; set; } = new int[4]; public C M() => new C { Buffer = { [^1] = 2 } }; }")]
    [InlineData(Indexed + "public C M() => new C { [^1] = 2 }; }")]
    [InlineData(Indexed + "public C M(System.Index j) => new C { [j] = 2 }; }")]
    [InlineData("class E { public int X; } class C { public int Length => 4; public C Slice(int start, int count) => this; public E this[int n] => new E(); public C M() => new C { [1..^1] = { [0] = { X = 2 } } }; }")]
    public void The_compiler_gates_implicit_indexer_binding(string source)
    {
        Compare(source, "CS9202", null);
    }

    [Theory]
    [InlineData(ExplicitIndex + "public C M() => new C { [^1] = 2 }; }")]
    [InlineData("class C { public int this[System.Range r] { get => 0; set {} } public C M() => new C { [1..^1] = 2 }; }")]
    [InlineData(Indexed + "public C M(int j) => new C { [j] = 2 }; }")]
    public void Explicit_indexers_use_the_same_syntax_in_both_versions(string source)
    {
        Compare(source, null, null);
    }

    [Fact]
    public void The_compiler_checks_the_receivers_implicit_indexer_shape()
    {
        const string source = "class C { public int this[int i] { get => 0; set {} } public C M(System.Index j) => new C { [j] = 2 }; }";
        Compare(source, "CS1503", "CS1503");
    }

    [Fact]
    public void Implicit_initializer_indexers_are_a_reviewed_compiler_feature()
    {
        const string id = "csharp-13.0.implicit-indexer-access-in-object-initializers";
        var entry = Assert.Single(FeatureCatalog.Inventory, feature => feature.Id == id);
        Assert.True(entry.Reviewed);
        Assert.Equal("semantic-or-tooling", entry.Classification);
        Assert.Equal("unimplemented", entry.Status);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp13").Profile);
        Assert.DoesNotContain(id, profile.RequestedFeatures);
        Assert.DoesNotContain(id, profile.MissingFeatures);
    }

    private static void Compare(string source, string? priorError, string? currentError)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp12);
        var after = Oracle.Observe(source, LanguageVersion.CSharp13);
        Assert.Empty(before.SyntaxDiagnostics);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.True(before.Tree.GetRoot().IsEquivalentTo(after.Tree.GetRoot()));
        CheckErrors(before, priorError);
        CheckErrors(after, currentError);

        using var prior = CSharpParser.Parse(new(source, "CSharp12", "initializer.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp13", "initializer.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(SyntaxDumper.Dump(prior.Tree), SyntaxDumper.Dump(current.Tree));
        Assert.Contains(Enumerable.Range(0, current.Tree.NodeCount), node => IndexInitializerNode.Is(current.Tree, node));
    }

    private static void CheckErrors(Observation observation, string? expected)
    {
        var errors = observation.CompilationDiagnostics.Where(item => item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        if (expected is null) Assert.Empty(errors);
        else Assert.Equal(expected, Assert.Single(errors).Id);
    }
}
