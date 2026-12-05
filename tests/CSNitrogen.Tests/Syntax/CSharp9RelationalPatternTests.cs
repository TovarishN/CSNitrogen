using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9RelationalPatternTests
{
    [Theory]
    [InlineData("class C { bool M(int x) => x is < -1; }", "< -1")]
    [InlineData("class C { bool M(int x) => x is >= 1 + 2 << 3; }", ">= 1 + 2 << 3")]
    [InlineData("class C { bool M(int x, bool ready) => x is > 1 + 2 && ready; }", "> 1 + 2")]
    [InlineData("class C { bool M(int x, bool ready) => x is > 0 == ready; }", "> 0")]
    [InlineData("class C { int M(int x) => x is < 2 ? 10 : 20; }", "< 2")]
    [InlineData("class C { bool M(int x) => x is < (1 | 2); }", "< (1 | 2)")]
    [InlineData("class C { bool M(int x) => x is <= checked(1 | 2); }", "<= checked(1 | 2)")]
    [InlineData("class C { bool M(int x) => x is >= nameof(C).Length; }", ">= nameof(C).Length")]
    [InlineData("class C { int this[int i] => 0; bool M(int x, C a) => x is < a[i: 1 | 2]; }", "< a[i: 1 | 2]")]
    [InlineData("class C { int this[int j, int i] => 0; bool M(int x, C a) => x is < a[1 | 2, i: 3]; }", "< a[1 | 2, i: 3]")]
    [InlineData("class C { int M(int x) => x switch { > 2 when x != 3 => 1, _ => 0 }; }", "> 2")]
    [InlineData("class C { int M(int x) { switch (x) { case <= 0: return 1; default: return 0; } } }", "<= 0")]
    [InlineData("class C { int P; bool M(C x) => x is { P: > 0 }; }", "> 0")]
    [InlineData("class C { bool M((int, int) x) => x is (<= 0, 3); }", "<= 0")]
    public void Relational_patterns_start_in_csharp9_and_keep_their_operand_boundary(string source, string patternText)
    {
        using var prior = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp9", "CSharp14" })
        {
            using var parsed = Parse(source, profile);
            Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
            var tree = parsed.Tree;
            int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => RelationalPatternNode.Is(tree, n));
            var pattern = RelationalPatternNode.Create(tree, index);
            var expected = patternText.Split(' ', 2);
            Assert.Equal(expected[0], tree.GetText(pattern.Operator.Index).ToString());
            Assert.Equal(expected[1], tree.GetText(pattern.Operand.Index).ToString());
        }
    }

    [Theory]
    [InlineData("class C { bool M(int x) => x is >=; }")]
    [InlineData("class C { bool M(int x) => x is == 0; }")]
    [InlineData("class C { bool M(int x) => x is << 0; }")]
    [InlineData("class C { int M(int x) => x switch { < 0 && true => 1, _ => 0 }; }")]
    [InlineData("class C { int P; bool M(C x) => x is { P: < 0 || true }; }")]
    [InlineData("class C { int M(int x) { switch (x) { case < 0 == true: return 1; default: return 0; } } }")]
    [InlineData("class C { bool M(int x, int[] q) => x is < from a in q select a | 1; }")]
    public void Malformed_relational_patterns_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_boolean_operator_owns_the_completed_is_test()
    {
        const string source = "class C { bool M(int x, bool ready) => x is > 1 + 2 && ready; }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => AndExpressionExpression.Is(tree, n));
        var conjunction = AndExpressionExpression.Create(tree, index);
        var test = IsRecursivePatternExpressionExpression.Create(tree, conjunction.Left.Index);
        var pattern = RelationalPatternNode.Create(tree, test.Pattern.Index);
        Assert.True(AddExpressionExpression.Is(tree, pattern.Operand.Index));
        Assert.Equal("ready", tree.GetText(conjunction.Right.Index).ToString());
    }

    [Fact]
    public void The_relational_pattern_module_composes_over_csharp8()
    {
        const string source = "class C { bool M(int x) => x is > 0; }";
        var builder = CSharp8Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(RelationalPatternsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.relational-patterns", profile.Features);
        Assert.DoesNotContain("csharp-9.0.relational-patterns", profile.MissingFeatures);
        Assert.DoesNotContain("csharp-9.0.pattern-matching-enhancements", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "relational-patterns.cs", []));
}
