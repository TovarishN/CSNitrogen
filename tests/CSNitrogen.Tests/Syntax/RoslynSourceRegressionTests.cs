using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

/// <summary>Forms from the Roslyn compiler sources that earlier grammars rejected or misread.</summary>
public class RoslynSourceRegressionTests
{
    [Theory]
    [InlineData("CSharp9", "class C { bool M(object x) => x is List<int> or A; }", "OrPattern", "List<int> or A")]
    [InlineData("CSharp9", "class C { bool M(object x) => x is null or List<int> or A; }", "OrPattern", "null or List<int> or A")]
    [InlineData("CSharp9", "class C { bool M(object x) => x is not List<int> and A; }", "AndPattern", "not List<int> and A")]
    [InlineData("CSharp9", "class C { void M(object x) { switch (x) { case List<int> or A: break; } } }", "OrPattern", "List<int> or A")]
    [InlineData("CSharp8", "class C { object M(object x) => x is T ? (y) : z; }", "ConditionalExpression", "x is T ? (y) : z")]
    [InlineData("CSharp8", "class C { object M(object s) => s is I ? ((I)s).K : (K?)null; }", "ConditionalExpression", "s is I ? ((I)s).K : (K?)null")]
    [InlineData("CSharp9", "class C { object M(object v) => v is A or B ? (E)n : m; }", "ConditionalExpression", "v is A or B ? (E)n : m")]
    [InlineData("CSharp8", "class C { object M(object x) => x is T (var a) ? a : z; }", "PositionalPattern", "T (var a)")]
    [InlineData("CSharp7", "class C { object M() => from s in a where s is T select s; }", "QueryExpression", "from s in a where s is T select s")]
    [InlineData("CSharp7", "class C { object M() => from s in a where s is T t select t; }", "DeclarationPattern", "T t")]
    [InlineData("CSharp6", "class C { object M() => (F)$\"{v}\"; }", "NamedCast", "(F)")]
    [InlineData("CSharp6", "class C { object M() => (F)$@\"{v}\"; }", "NamedCast", "(F)")]
    [InlineData("CSharp8", "class C { object M() => (F)@$\"{v}\"; }", "NamedCast", "(F)")]
    public void Roslyn_source_forms_parse(string profile, string source, string kind, string text)
    {
        foreach (var current in new[] { profile, "CSharp15" })
        {
            using var parsed = Parse(source, current);
            Assert.True(parsed.Accepted, current + ": " + string.Join(" | ", parsed.Issues));
            var tree = parsed.Tree;
            Assert.Contains(Enumerable.Range(0, tree.NodeCount),
                n => tree.Language!.GetKindName(tree.Kind(n)) == kind && tree.GetText(n).SequenceEqual(text));
        }
    }

    [Fact]
    public void A_conditional_after_is_is_not_a_positional_pattern()
    {
        using var parsed = Parse("class C { object M(object x) => x is T ? (y) : z; }", "CSharp15");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.DoesNotContain(Enumerable.Range(0, parsed.Tree.NodeCount),
            n => parsed.Tree.Language!.GetKindName(parsed.Tree.Kind(n)) == "PositionalPattern");
    }

    [Theory]
    [InlineData("CSharp12", "class C; struct S(int a); interface I; enum E;")]
    [InlineData("CSharp12", "class D { class E; struct S(int a); interface I; enum K; }")]
    [InlineData("CSharp11", "namespace N { class C { class D { class E { int x; } } } }")]
    [InlineData("CSharp15", "namespace N { class C { class D { class E { int x; } } } }")]
    public void Type_bodies_parse_once_in_either_form(string profile, string source)
    {
        using var parsed = Parse(source, profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Theory]
    [InlineData("namespace N { class C { int x; ; }")]
    [InlineData("namespace N { struct S { int x; ; }")]
    [InlineData("namespace N { enum E { A ; }")]
    [InlineData("class C }")]
    public void A_braced_body_cannot_close_with_a_semicolon(string source)
    {
        using var parsed = Parse(source, "CSharp15");
        Assert.False(parsed.Accepted);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "roslyn-regressions.cs", []));
}
