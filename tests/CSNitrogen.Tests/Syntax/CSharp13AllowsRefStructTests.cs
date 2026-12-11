using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp13AllowsRefStructTests
{
    [Theory]
    [InlineData("class C<T> where T : allows ref struct {}")]
    [InlineData("class C<T> where T : new(), allows ref struct {}")]
    [InlineData("class C<T> where T : struct, allows ref struct {}")]
    [InlineData("interface I {} class C<T> where T : unmanaged, I, allows ref struct {}")]
    [InlineData("interface I<T> where T : allows ref struct {}")]
    [InlineData("delegate void F<T>() where T : allows ref struct;")]
    [InlineData("record R<T> where T : allows ref struct;")]
    [InlineData("class C { void M<T>() where T : allows ref struct {} }")]
    [InlineData("class C { void M() { void F<T>() where T : allows /* trivia */ ref struct {} } }")]
    [InlineData("class C<T,U> where T : notnull, allows ref struct where U : class {}")]
    public void The_anti_constraint_starts_in_csharp13(string source)
    {
        using var prior = Parse(source, "CSharp12");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp13", "CSharp14" })
        {
            using var current = Parse(source, profile);
            AssertAccepted(current);
            Assert.Single(AntiConstraints(current.Tree));
        }
    }

    [Theory]
    [InlineData("class, allows ref struct")]
    [InlineData("class?, allows ref struct")]
    [InlineData("class /* trivia */ ?, allows ref struct")]
    [InlineData("allows ref struct, new()")]
    [InlineData("allows ref struct, allows ref struct")]
    [InlineData("new(), I, allows ref struct")]
    [InlineData("struct, new(), allows ref struct")]
    [InlineData("allows refstruct")]
    [InlineData("allowsref struct")]
    [InlineData("allows ref structX")]
    [InlineData("@allows ref struct")]
    [InlineData(@"allo\u0077s ref struct")]
    public void Invalid_spelling_or_placement_reports_a_syntax_issue(string constraint)
    {
        using var current = Parse("interface I {} class C<T> where T : " + constraint + " {}", "CSharp13");
        Assert.False(current.Accepted);
        Assert.NotEmpty(current.Issues);
    }

    [Theory]
    [InlineData("allows")]
    [InlineData("@allows")]
    [InlineData(@"allo\u0077s")]
    public void Allows_is_still_available_as_a_named_type(string identifier)
    {
        using var candidate = Parse("class allows {} class C<T> where T : " + identifier + " {}", "CSharp13");
        AssertAccepted(candidate);
        Assert.Empty(AntiConstraints(candidate.Tree));
    }

    [Fact]
    public void The_anti_constraint_can_be_composed_over_csharp12()
    {
        const string source = "class C<T> where T : allows ref struct {}";
        var builder = CSharp12Composition.CreateBuilder();
        using var original = builder.Build().Parse(source, CSharp12Composition.Start);
        using var added = builder.Add(AllowsRefStructModule.Instance).Build().Parse(source, CSharp12Composition.Start);
        Assert.True(!original.Success || original.HasErrors);
        Assert.True(added.Success && !added.HasErrors);
        Assert.Single(AntiConstraints(added.Tree));

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp13").Profile);
        Assert.Contains("csharp13.allows-ref-struct", profile.Features);
        Assert.DoesNotContain("csharp-13.0.ref-struct-interfaces", profile.MissingFeatures);
    }

    [Fact]
    public void Extending_a_named_constraint_incrementally_matches_a_fresh_parse()
    {
        const string before = "class allows {} class C<T> where T : allows { void M() {} }";
        const string after = "class allows {} class C<T> where T : allows ref struct { void M() {} }";
        var request = new ParseRequest(after, "CSharp13", "allows-ref-struct.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);
        Assert.Empty(AntiConstraints(original.Tree));
        Assert.Single(AntiConstraints(changed.Tree));
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "allows-ref-struct.cs", []));

    private static IEnumerable<int> AntiConstraints(SyntaxTree tree) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => AllowsRefStructConstraintConstraintExtension.Is(tree, node));

    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
