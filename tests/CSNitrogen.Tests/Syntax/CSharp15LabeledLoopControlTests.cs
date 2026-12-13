using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp15LabeledLoopControlTests
{
    [Fact]
    public void Typed_jumps_keep_the_authored_label_and_span()
    {
        const string body = "@if: while (true) { if (flag) break /* gap */ @if; continue @if; }";
        using var document = Parse(body);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var exit = LabeledBreakStatementEmbeddedStatement.Create(tree,
            Assert.Single(Nodes(tree, LabeledBreakStatementEmbeddedStatement.Is)));
        var repeat = LabeledContinueStatementEmbeddedStatement.Create(tree,
            Assert.Single(Nodes(tree, LabeledContinueStatementEmbeddedStatement.Is)));
        Assert.Equal("break /* gap */ @if;", tree.GetText(exit.Index).ToString());
        Assert.Equal("continue @if;", tree.GetText(repeat.Index).ToString());
        Assert.Equal("@if", tree.GetText(exit.Label.Index).ToString());
        Assert.Equal("@if", tree.GetText(repeat.Label.Index).ToString());
        Assert.NotEqual(exit.Label.Span.Start, repeat.Label.Span.Start);
    }

    [Theory]
    [InlineData("outer: while (flag) { while (flag) break outer; }")]
    [InlineData("outer: for (;;) { switch (i) { case 1: continue outer; } }")]
    [InlineData("done: switch (i) { case 1: break done; }")]
    [InlineData("again: do { continue again; } while (flag);")]
    [InlineData("items: foreach (var item in xs) if (flag) break items;")]
    [InlineData(@"loop: while (flag) { break l\u006Fop; }")]
    public void CSharp15_accepts_labeled_jumps_and_CSharp14_rejects_them(string body)
    {
        using var earlier = Parse(body, "CSharp14");
        using var current = Parse(body);
        Assert.False(earlier.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Single(Nodes(current.Tree, LabeledBreakStatementEmbeddedStatement.Is)
            .Concat(Nodes(current.Tree, LabeledContinueStatementEmbeddedStatement.Is)));
    }

    [Theory]
    [InlineData("break 1;")]
    [InlineData("break (outer);")]
    [InlineData("break @;")]
    [InlineData("continue outer extra;")]
    [InlineData("continue outer")]
    public void Rejects_malformed_operands(string statement)
    {
        using var document = Parse("outer: while (flag) { " + statement + " }");
        Assert.False(document.Accepted);
        Assert.NotEmpty(document.Issues);
    }

    [Theory]
    [InlineData("CSharp14")]
    [InlineData("CSharp15")]
    public void Unlabeled_jumps_and_keyword_prefixed_names_keep_existing_trees(string profile)
    {
        using var document = Parse("outer: while (flag) { breakout(); if (flag) break; else continue; }", profile);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.Equal(2, Nodes(document.Tree, JumpStatementNode.Is).Count());
        Assert.Single(Nodes(document.Tree, InvocationExpressionExpression.Is));
        Assert.Empty(Nodes(document.Tree, LabeledBreakStatementEmbeddedStatement.Is));
        Assert.Empty(Nodes(document.Tree, LabeledContinueStatementEmbeddedStatement.Is));
    }

    [Fact]
    public void Reports_a_separately_selectable_capability()
    {
        const string feature = "csharp15.labeled-loop-control";
        const string grammar = "Grammars/LabeledLoopControl.ngr";
        var older = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        var current = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp15").Profile);
        Assert.DoesNotContain(feature, older.Features);
        Assert.DoesNotContain(grammar, older.Grammars);
        Assert.Contains(feature, current.Features);
        Assert.Contains(grammar, current.Grammars);
        Assert.DoesNotContain("csharp-15.0.labeled-break-and-continue", current.MissingFeatures);
        var incomplete = ProfileResolver.ResolveCustom("incomplete", [feature]);
        Assert.Null(incomplete.Profile);
        Assert.Contains(incomplete.Issues, issue =>
            issue.Code == "missing-requirement" && issue.Message.Contains("'baseline.statements'", StringComparison.Ordinal));
    }

    private static ParseDocument Parse(string body, string profile = "CSharp15") =>
        CSharpParser.Parse(new("class C { void M() { " + body + " } }", profile, "jumps.cs", []));

    private static IEnumerable<int> Nodes(SyntaxTree tree, Func<SyntaxTree, int, bool> predicate) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => predicate(tree, node));
}
