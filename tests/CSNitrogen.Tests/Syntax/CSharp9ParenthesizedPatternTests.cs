using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9ParenthesizedPatternTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is (int); }", "(int)")]
    [InlineData("class C { bool M(object x) => x is (int i) && i > 0; }", "(int i)")]
    [InlineData("class C { bool M(object x) => x is (>= 1); }", "(>= 1)")]
    [InlineData("class C { bool M(object x) => x is ({}); }", "({})")]
    [InlineData("class C { bool M((int, int) x) => x is ((1, 2)); }", "((1, 2))")]
    [InlineData("class C { int P; bool M(C x) => x is { P: (> 0) }; }", "(> 0)")]
    [InlineData("class C { int M(object x) => x switch { (int) => 1, _ => 0 }; }", "(int)")]
    [InlineData("class C { int M(object x) => x switch { (int i) when i > 0 => 1, _ => 0 }; }", "(int i)")]
    [InlineData("class C { int M(object x) { switch (x) { case (int i) when i > 0: return i; default: return 0; } } }", "(int i)")]
    public void Patterns_can_be_grouped_from_csharp9(string source, string group)
    {
        using var prior = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp9", "CSharp14" })
        {
            using var parsed = Parse(source, profile);
            Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
            var tree = parsed.Tree;
            int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => ParenthesizedPatternNode.Is(tree, n));
            var pattern = ParenthesizedPatternNode.Create(tree, index);
            Assert.Equal(group, tree.GetText(pattern.Index).ToString());
            Assert.Equal(group[1..^1], tree.GetText(pattern.Value.Index).ToString());
        }
    }

    [Theory]
    [InlineData("class C { bool M(int x) => x is (1); }")]
    [InlineData("class C { bool M(int x) => x is (1 | 2); }")]
    [InlineData("class C { bool M((int, int) x) => x is (1, 2); }")]
    [InlineData("class C { bool M(object x) => x is (1) p; }")]
    [InlineData("class C { bool M(object x) => x is (int,int)[]?[]; }")]
    [InlineData("class C { int M(int x) => x switch { (1) => 1, _ => 0 }; }")]
    [InlineData("class C { bool M(int x) => x is (int)-1; }")]
    [InlineData("class C { int M(int x) => x switch { (int)-1 => 1, _ => 0 }; }")]
    [InlineData("class C { bool M(object x) => x is (int i) p; }")]
    [InlineData("class C { const int One = 1; bool M(int x) => x is (int)One; }")]
    [InlineData("class C { const int One = 1; bool M(int x) => x is ((int)One); }")]
    [InlineData("class C { const int One = 1; bool M(int x) => x is (int)(One); }")]
    [InlineData("class C { const int One = 1; int M(int x) => x switch { (int)One => 1, _ => 0 }; }")]
    [InlineData("class C { const int when = 1; int M(int x) => x switch { (int)when when x > 0 => 1, _ => 0 }; }")]
    [InlineData("class C { const int when = 1; int M(int x) { switch (x) { case (int)when when x > 0: return 1; default: return 0; } } }")]
    public void Established_parenthesis_forms_keep_their_shapes(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(Shape(prior), Shape(current));

        static (string Kind, Nitrogen.TextSpan Span)[] Shape(ParseDocument parsed) =>
            Enumerable.Range(0, parsed.Tree.NodeCount)
                .Select(n => (parsed.Tree.Language!.GetKindName(parsed.Tree.Kind(n)), parsed.Tree.Span(n)))
                .ToArray();
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is (int i; }")]
    [InlineData("class C { bool M(object x) => x is (int i,); }")]
    [InlineData("class C { int M(object x, bool ok) => x switch { (int) when ok => 1, _ => 0 }; }")]
    public void Malformed_groups_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_grouping_module_composes_over_csharp8()
    {
        const string source = "class C { bool M(object x) => x is (int i) && i > 0; }";
        var builder = CSharp8Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(ParenthesizedPatternsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.parenthesized-patterns", profile.Features);
        Assert.DoesNotContain("csharp-9.0.parenthesized-patterns", profile.MissingFeatures);
        Assert.DoesNotContain("csharp-9.0.pattern-matching-enhancements", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "parenthesized-patterns.cs", []));
}
