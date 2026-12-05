using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9LogicalPatternTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is not null; }", "NotPattern", "not null")]
    [InlineData("class C { bool M(object x) => x is not int; }", "NotPattern", "not int")]
    [InlineData("class C { bool M(int x, bool ready) => x is not 0 && ready; }", "NotPattern", "not 0")]
    [InlineData("class C { bool M(object x) => x is int and > 0; }", "AndPattern", "int and > 0")]
    [InlineData("class C { bool M(int x) => x is 1 or 2 and not 3; }", "OrPattern", "1 or 2 and not 3")]
    [InlineData("class C { bool M(int x) => x is (1 or 2) and not 3; }", "AndPattern", "(1 or 2) and not 3")]
    [InlineData("class C { bool M(object x) => x is { } and not string; }", "AndPattern", "{ } and not string")]
    [InlineData("class C { bool M(object x) => x is (int) and > 0; }", "AndPattern", "(int) and > 0")]
    [InlineData("class C { int P; bool M(C x) => x is { P: 1 or 2 }; }", "OrPattern", "1 or 2")]
    [InlineData("class C { int M(int x) => x switch { >= 1 and <= 3 when x != 2 => 1, _ => 0 }; }", "AndPattern", ">= 1 and <= 3")]
    [InlineData("class C { int M(int x) { switch (x) { case 1 or 2: return 1; default: return 0; } } }", "OrPattern", "1 or 2")]
    [InlineData("class C { const int A = 1; bool M(int x) => x is (A) or 2; }", "OrPattern", "(A) or 2")]
    [InlineData("class C { bool M(object x) => x is int i or string s; }", "OrPattern", "int i or string s")]
    [InlineData("class C { const int and = 2; bool M(int x) => x is not (int)and; }", "NotPattern", "not (int)and")]
    [InlineData("class C { int P; bool M(C x) => x is not { P: 1 } and; }", "NotPattern", "not { P: 1 } and")]
    [InlineData("class C { const int and = 2; bool M(int x) => x is 0 or (System.Int32)and; }", "OrPattern", "0 or (System.Int32)and")]
    [InlineData("class C { bool M(object x) => x is not int is bool; }", "NotPattern", "not int")]
    [InlineData("class C { bool M(object x) => x is not int as object != null; }", "NotPattern", "not int")]
    [InlineData("class C { bool M(object x, bool ready) => x switch { not int when ready => true, _ => false }; }", "NotPattern", "not int")]
    [InlineData("class C { bool M(object x, bool ready) => x switch { string or int when ready => true, _ => false }; }", "OrPattern", "string or int")]
    [InlineData("class C { bool M(object x, bool ready) { switch (x) { case not int when ready: return true; default: return false; } } }", "NotPattern", "not int")]
    [InlineData("class C { bool M(int x) => x is not (1 or 2); }", "NotPattern", "not (1 or 2)")]
    [InlineData("class C { bool M(object x) => x is not {}; }", "NotPattern", "not {}")]
    [InlineData("class C { bool M(object x, bool ready) => x is not int ? ready : true; }", "NotPattern", "not int")]
    [InlineData("class C { bool M(object x, bool ready) => x is int or string ? ready : true; }", "OrPattern", "int or string")]
    [InlineData("class C { bool M(object x, bool ready) => x is not int[] ? ready : true; }", "NotPattern", "not int[]")]
    public void Logical_patterns_start_in_csharp9(string source, string kind, string text)
    {
        using var prior = Parse(source, "CSharp8");
        Assert.DoesNotContain(Enumerable.Range(0, prior.Tree.NodeCount),
            n => prior.Tree.Language!.GetKindName(prior.Tree.Kind(n)) == kind);
        foreach (var profile in new[] { "CSharp9", "CSharp14" })
        {
            using var parsed = Parse(source, profile);
            Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
            var tree = parsed.Tree;
            Assert.Contains(Enumerable.Range(0, tree.NodeCount),
                n => tree.Language!.GetKindName(tree.Kind(n)) == kind && tree.GetText(n).SequenceEqual(text));
        }
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is int and && and > 0; }")]
    [InlineData("class C { bool M(object x) => x is int or; }")]
    [InlineData("class C { bool M(object x) => x is int @and; }")]
    [InlineData("class C { class @not {} bool M(object x) => x is @not; }")]
    [InlineData("class C { const int or = 1; bool M(int x) => x is or; }")]
    [InlineData("class C { int P; int M(C x) => x switch { { P: int when } => when, _ => 0 }; }")]
    public void Contextual_words_can_still_be_names(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(Shape(prior), Shape(current));

        static (string Kind, Nitrogen.TextSpan Span)[] Shape(ParseDocument result) =>
            Enumerable.Range(0, result.Tree.NodeCount)
                .Select(n => (result.Tree.Language!.GetKindName(result.Tree.Kind(n)), result.Tree.Span(n)))
                .ToArray();
    }

    [Theory]
    [InlineData("1 or 2 and not 3", "OrPattern", "1", "2 and not 3")]
    [InlineData("(1 or 2) and not 3", "AndPattern", "(1 or 2)", "not 3")]
    [InlineData("1 or 2 or 3", "OrPattern", "1 or 2", "3")]
    [InlineData("> 0 and < 5 and not 3", "AndPattern", "> 0 and < 5", "not 3")]
    public void Binary_pattern_nodes_preserve_precedence_and_associativity(string text, string kind, string left, string right)
    {
        using var parsed = Parse($"class C {{ bool M(int x) => x is {text}; }}", "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => tree.Language!.GetKindName(tree.Kind(n)) == kind && tree.GetText(n).SequenceEqual(text));
        Assert.Equal(left, tree.GetText(tree.Child(n, 0)).ToString());
        Assert.Equal(right, tree.GetText(tree.Child(n, 2)).ToString());
    }

    [Theory]
    [InlineData("class C { bool M(int x) => x is not; }")]
    [InlineData("class C { bool M(int x) => x is not not; }")]
    [InlineData("class C { bool M(int x) => x is (not) or 2; }")]
    [InlineData("class C { int M(int x) => x switch { not => 0, _ => 1 }; }")]
    [InlineData("class C { int M(int x) { switch (x) { case not: return 0; default: return 1; } } }")]
    public void An_unescaped_not_requires_a_pattern(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void A_qualified_type_cast_inside_a_logical_pattern_keeps_its_expression_node()
    {
        const string source = "class C { const int and = 2; bool M(int x) => x is 0 or (System.Int32)and; }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int cast = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => CastExpressionExpression.Is(tree, n));
        Assert.Equal("(System.Int32)and", tree.GetText(cast).ToString());
    }

    [Fact]
    public void The_logical_module_composes_with_the_other_pattern_modules()
    {
        const string source = "class C { bool M(int x) => x is (>= 1) and not 2; }";
        var builder = CSharp8Composition.CreateBuilder()
            .Add(TypePatternsModule.Instance).Add(RelationalPatternsModule.Instance).Add(ParenthesizedPatternsModule.Instance);
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(LogicalPatternsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.logical-patterns", profile.Features);
        Assert.DoesNotContain("csharp-9.0.pattern-matching-enhancements", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "logical-patterns.cs", []));
}
