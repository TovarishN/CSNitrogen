using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp15ClosedHierarchyTests
{
    [Theory]
    [InlineData("public closed class A {}")]
    [InlineData("public closed class A { public abstract int M(); }")]
    [InlineData("closed record A(int N);")]
    [InlineData("public closed record class A;")]
    [InlineData("closed public partial class A {}")]
    [InlineData("file closed class A;")]
    [InlineData("class Outer { protected closed class A {} }")]
    [InlineData("interface I { closed class A {} }")]
    [InlineData("closed class A<T>(T value) { public T Value = value; }")]
    public void Closed_declarations_have_a_typed_modifier_in_CSharp15(string source)
    {
        using var older = Parse(source, "CSharp14");
        using var current = Parse(source);
        Assert.False(older.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        var modifier = ClosedModifierModifier.Create(current.Tree, Assert.Single(ClosedNodes(current.Tree)));
        Assert.Equal("closed", current.Tree.GetText(modifier.Keyword.Index).ToString());
        Assert.Equal(source.IndexOf("closed", StringComparison.Ordinal), modifier.Keyword.Span.Start);
    }

    [Theory]
    [InlineData("abstract closed class C {}", "implicitly abstract", "abstract")]
    [InlineData("closed sealed class C {}", "cannot be sealed or static", "sealed")]
    [InlineData("static closed class C {}", "cannot be sealed or static", "static")]
    [InlineData("closed closed class C {}", "can occur only once", "closed")]
    [InlineData("closed struct C {}", "only on class and record class", "closed")]
    [InlineData("closed record struct C;", "only on class and record class", "closed")]
    [InlineData("closed interface C {}", "only on class and record class", "closed")]
    [InlineData("closed enum C { E }", "only on class and record class", "closed")]
    [InlineData("closed delegate void C();", "only on class and record class", "closed")]
    public void Invalid_targets_and_combinations_point_to_the_modifier(
        string source, string message, string spelling)
    {
        using var document = Parse(source);
        Assert.False(document.Accepted);
        var issue = Assert.Single(document.Issues, i => i.Message.Contains(message, StringComparison.Ordinal));
        Assert.Equal(spelling, source.Substring(issue.Span.Start, issue.Span.Length));
    }

    [Theory]
    [InlineData("class closed {}")]
    [InlineData("class C<closed> {}")]
    [InlineData("using closed = System.Text; class C {}")]
    [InlineData("using closed = int[]; class C {}")]
    [InlineData("global using closed = System.Text; class C {}")]
    public void Unescaped_type_and_using_alias_names_are_restricted_in_CSharp15(string source)
    {
        using var older = Parse(source, "CSharp14");
        using var current = Parse(source);
        Assert.True(older.Accepted, string.Join(" | ", older.Issues));
        Assert.False(current.Accepted);
        var issue = Assert.Single(current.Issues, i => i.Message.Contains("cannot be named closed", StringComparison.Ordinal));
        Assert.Equal("closed", source.Substring(issue.Span.Start, issue.Span.Length));
    }

    [Theory]
    [InlineData("class C { int closed; void M(int closed) {} }")]
    [InlineData("class @closed {} class C { @closed record; @closed Get() => record; }")]
    [InlineData(@"class cl\u006Fsed {}")]
    [InlineData("class @closed {} class C { closed field; closed Get() => new closed(); }")]
    [InlineData("using @closed = System.Text; class C {}")]
    [InlineData("namespace closed { class C {} }")]
    [InlineData("extern alias closed; class C {}")]
    public void Other_identifiers_keep_their_ordinary_shape(string source)
    {
        using var document = Parse(source);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.Empty(ClosedNodes(document.Tree));
    }

    [Theory]
    [InlineData("partial closed class C {}")]
    [InlineData("public @closed class C {}")]
    [InlineData(@"public cl\u006Fsed class C {}")]
    public void Invalid_modifier_spelling_or_order_is_rejected(string source)
    {
        using var document = Parse(source);
        Assert.False(document.Accepted);
    }

    [Fact]
    public void Reports_a_separately_selectable_capability()
    {
        const string feature = "csharp15.closed-hierarchies";
        const string grammar = "Grammars/ClosedHierarchies.ngr";
        var older = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        var current = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp15").Profile);
        Assert.DoesNotContain(feature, older.Features);
        Assert.DoesNotContain(grammar, older.Grammars);
        Assert.Contains(feature, current.Features);
        Assert.Contains(grammar, current.Grammars);
        Assert.DoesNotContain("csharp-15.0.closed-hierarchies", current.MissingFeatures);
        var incomplete = ProfileResolver.ResolveCustom("incomplete", [feature]);
        Assert.Null(incomplete.Profile);
        Assert.Contains(incomplete.Issues, issue =>
            issue.Code == "missing-requirement" && issue.Message.Contains("'csharp9.record-declarations'", StringComparison.Ordinal));
    }

    private static ParseDocument Parse(string source, string profile = "CSharp15") =>
        CSharpParser.Parse(new(source, profile, "closed.cs", []));

    private static IEnumerable<int> ClosedNodes(SyntaxTree tree) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => ClosedModifierModifier.Is(tree, node));
}
