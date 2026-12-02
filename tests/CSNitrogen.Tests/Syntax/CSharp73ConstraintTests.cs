using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp73ConstraintTests
{
    [Theory]
    [InlineData("class C<T> where T:unmanaged {}")]
    [InlineData("class C<T> where T:unmanaged, System.Enum {}")]
    [InlineData("interface I{} interface unmanaged{} class C<T> where T:I, unmanaged {}")]
    [InlineData("class unmanaged{} class C<T> where T:unmanaged,new() {}")]
    [InlineData("using unmanaged=N.I; namespace N{public interface I{}} class C<T> where T:unmanaged,new() {}")]
    [InlineData("class C { void M(){int L<T>() where T:unmanaged => 0;} }")]
    public void Bare_unmanaged_has_a_candidate_node_starting_in_csharp73(string source)
    {
        using var prior = Parse(source, "CSharp7_2");
        using var current = Parse(source, "CSharp7_3");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.DoesNotContain(Kinds(prior), kind => kind == "UnmanagedConstraintCandidate");
        Assert.Single(Kinds(current), kind => kind == "UnmanagedConstraintCandidate");
    }

    [Theory]
    [InlineData("class @unmanaged{} class C<T> where T:@unmanaged {}")]
    [InlineData("class C<T> where T:\\u0075nmanaged {}")]
    [InlineData("class C<T> where T:N.unmanaged {}")]
    [InlineData("class C<T> where T:unmanaged /* trivia */ .I {}")]
    [InlineData("class C<T> where T:unmanaged::I {}")]
    [InlineData("class C<T> where T:unmanaged<int> {}")]
    [InlineData("class C<T> where T:unmanaged /* trivia */ <int> {}")]
    [InlineData("class C<T> where T:unmanagedType {}")]
    [InlineData("class C<T> where T:unmanaged\\u0054ype {}")]
    [InlineData("class unmanaged {} class C { unmanaged M()=>null; }")]
    [InlineData("using E=System.Enum; class C<T,U,V> where T:E where U:global::System.Delegate where V:System.MulticastDelegate {}")]
    public void Escaped_qualified_and_ordinary_names_keep_their_type_trees(string source)
    {
        using var parsed = Parse(source, "CSharp7_3");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.DoesNotContain(Kinds(parsed), kind => kind == "UnmanagedConstraintCandidate");
    }

    [Fact]
    public void The_candidate_retains_a_named_type_reference()
    {
        const string source = "class C<T> where T:unmanaged {}";
        using var prior = Parse(source, "CSharp7_2");
        using var parsed = Parse(source, "CSharp14");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => UnmanagedConstraintCandidateConstraintExtension.Is(tree, n));
        var candidate = UnmanagedConstraintCandidateConstraintExtension.Create(tree, node);
        Assert.True(TypeSyntaxTypeReference.Is(tree, candidate.Type.Index));
        Assert.Equal("unmanaged", tree.GetText(candidate.Type.Index).ToString());
        int previousType = Assert.Single(Enumerable.Range(0, prior.Tree.NodeCount),
            n => TypeSyntaxTypeReference.Is(prior.Tree, n) && prior.Tree.GetText(n).SequenceEqual("unmanaged"));
        Assert.Equal(prior.Tree.Span(previousType), tree.Span(candidate.Type.Index));
    }

    [Fact]
    public void The_module_can_be_selected_with_the_existing_generics_grammar()
    {
        const string source = "class C<T> where T:unmanaged {}";
        var baseline = CSharp2Composition.CreateBuilder().Build();
        var extended = CSharp2Composition.CreateBuilder().Add(UnmanagedConstraintsModule.Instance).Build();
        using var ordinary = baseline.Parse(source, CSharp2Composition.Start);
        using var candidate = extended.Parse(source, CSharp2Composition.Start);
        Assert.True(ordinary.Success && !ordinary.HasErrors);
        Assert.True(candidate.Success && !candidate.HasErrors);
        Assert.DoesNotContain(Enumerable.Range(0, ordinary.Tree.NodeCount),
            n => UnmanagedConstraintCandidateConstraintExtension.Is(ordinary.Tree, n));
        Assert.Single(Enumerable.Range(0, candidate.Tree.NodeCount),
            n => UnmanagedConstraintCandidateConstraintExtension.Is(candidate.Tree, n));
    }

    private static IEnumerable<string> Kinds(ParseDocument document) =>
        Enumerable.Range(0, document.Tree.NodeCount)
            .Select(node => document.Tree.Language!.GetKindName(document.Tree.Kind(node)));

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "constraint.cs", []));
}
