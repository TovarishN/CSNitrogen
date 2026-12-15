using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

/// <summary>
/// The <c>scan(PatternCombinator)</c> test of <c>LogicalPatterns.ngr</c> rejects a compound pattern
/// before its lookahead parses a primary when no <c>and</c> or <c>or</c> is at the pattern's own
/// level. It must accept every pattern whose primary a combinator follows, whatever the primary holds.
/// </summary>
public class PatternCombinatorScanTests
{
    [Theory]
    [InlineData("o is A or B", 1)]
    [InlineData("o is int or null", 1)]
    [InlineData("o is System.Collections.Generic.Dictionary<int, string> or null", 1)]
    [InlineData("o is >= 1 and <= 9", 1)]
    [InlineData("o is > 1 >> 2 and < 3", 1)]
    [InlineData("o is { P: 1 } or null", 1)]
    [InlineData("o is (A or B) and C", 2)]
    [InlineData("o is global::A.B or C", 1)]
    [InlineData("o is A.B(1) and C", 1)]
    [InlineData("o is \")\" or \";\"", 1)]
    [InlineData("o is ':' or '='", 1)]
    [InlineData("o is int[] or null", 1)]
    [InlineData("o is A /* ; */ or B", 1)]
    [InlineData("o is !true or false", 1)]
    [InlineData("o is A a and { }", 1)]
    [InlineData("o is { P: A or B, Q: C }", 1)]
    [InlineData("o is [A or B, ..]", 1)]
    [InlineData("o switch { A or B => true, _ => false }", 1)]
    [InlineData("o is when or B", 1)]
    [InlineData("o is A and not B", 1)]
    public void Patterns_with_a_combinator_still_parse_as_compound(string expression, int combinators)
    {
        using var parsed = Parse(expression);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(combinators, Count(parsed, "AndPattern") + Count(parsed, "OrPattern"));
    }

    [Theory]
    [InlineData("o is A")]
    [InlineData("o is A a ? a : null")]
    [InlineData("o is A && b")]
    [InlineData("o is A == b")]
    [InlineData("o is { P: A, Q: B }")]
    [InlineData("o switch { A => true, _ => false }")]
    [InlineData("o is A ? b ?? c : d")]
    public void Patterns_without_one_parse_as_before(string expression)
    {
        using var parsed = Parse(expression);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(0, Count(parsed, "AndPattern") + Count(parsed, "OrPattern"));
    }

    [Fact]
    public void A_case_label_with_a_combinator_and_a_guard_parses_as_compound()
    {
        using var parsed = CSharpParser.Parse(new(
            "class C { void M(object o, bool b) { switch (o) { case A or B when b: break; } } }",
            "CSharp15", "pattern-scan.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(1, Count(parsed, "OrPattern"));
    }

    private static ParseDocument Parse(string expression) =>
        CSharpParser.Parse(new($"class C {{ object M(object o, bool b, object a, object c, object d) => {expression}; }}",
            "CSharp15", "pattern-scan.cs", []));

    /// <summary>The number of nodes whose kind name is <paramref name="kind"/>, the name without its module.</summary>
    private static int Count(ParseDocument parsed, string kind)
    {
        var tree = parsed.Tree;
        return Enumerable.Range(0, tree.NodeCount).Count(node =>
            tree.Language!.GetKindName(tree.Kind(node)) is { } name
            && (name == kind || name.EndsWith("." + kind, StringComparison.Ordinal)));
    }
}
