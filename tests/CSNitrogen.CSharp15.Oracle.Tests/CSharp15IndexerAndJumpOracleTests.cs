using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nitrogen;

namespace CSNitrogen.CSharp15.Oracle.Tests;

public sealed partial class CSharp15OracleTests
{
    [Theory]
    [InlineData("public int this[int i] => box.Get(i);")]
    [InlineData("public int this[int i] { get => box.Get(i); private set {} }")]
    [InlineData("public ref readonly int this[int i] { get { return ref box.Value; } }")]
    [InlineData("public extern int this[int i] { get; set; }")]
    [InlineData("public int this[scoped System.ReadOnlySpan<int> i] => i.Length;")]
    public void Extension_indexers_share_indexer_spans_across_versions(string member)
    {
        string source = ExtensionSource("Box box", member);
        var older = RoslynOracle.Observe(source, LanguageVersion.CSharp14);
        var current = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        AssertVersionError(older);
        Assert.Empty(current.CompilationErrors);
        var oldIndexer = Assert.Single(older.Root.DescendantNodes().OfType<IndexerDeclarationSyntax>());
        var newIndexer = Assert.Single(current.Root.DescendantNodes().OfType<IndexerDeclarationSyntax>());
        Assert.Equal(oldIndexer.ParameterList.Span, newIndexer.ParameterList.Span);

        using var oldParser = Parse(source, "CSharp14");
        using var newParser = Parse(source, "CSharp15");
        Assert.False(oldParser.Accepted);
        var error = Assert.Single(oldParser.Issues);
        Assert.Equal("CSN2003", error.Code);
        Assert.Equal(IssueCategory.UnavailableFeature, error.Category);
        AssertAccepted(newParser);
        Assert.Equal(error.Span, IndexerSpans(oldParser.Tree).Declaration);

        var spans = IndexerSpans(newParser.Tree);
        Assert.Equal(newIndexer.ThisKeyword.Span.Start, spans.This.Start);
        Assert.Equal(newIndexer.ThisKeyword.Span.Length, spans.This.Length);
        Assert.Equal(newIndexer.ParameterList.Span.Start, spans.Parameters.Start);
        Assert.Equal(newIndexer.ParameterList.Span.Length, spans.Parameters.Length);
        Assert.Equal(IndexerSpans(oldParser.Tree), spans);
    }

    [Theory]
    [InlineData("Box", "public int this[int i] => i;", "CS9303", "requires a named receiver", "this[int i]")]
    [InlineData("Box box", "public static int this[int i] => i;", "CS0106", "cannot be static", "static")]
    [InlineData("Box box", "public int this[int i] { get => i; init {} }", "CS9304", "cannot declare an init accessor", "init")]
    [InlineData("Box box", "public int this[int i] { get => i; protected internal set {} }", "CS9302", "accessor cannot be protected", "protected internal")]
    [InlineData("Box box", "public ref int this[int i] { get => ref box.Value; set {} }", "CS8147", "cannot have a set accessor", "set")]
    [InlineData("Box box", "public extern int this[int i] => i;", "CS0179", "cannot have a body", "=> i;")]
    [InlineData("Box box", "public int this[int i] { get; }", "CS0501", "requires a body", ";")]
    public void Extension_indexer_policy_rejects_source_local_restrictions(
        string receiver, string member, string compilerCode, string parserMessage, string spelling)
    {
        string source = ExtensionSource(receiver, member);
        var roslyn = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        Assert.Empty(roslyn.SyntaxErrors);
        Assert.Equal(compilerCode, Assert.Single(roslyn.CompilationErrors).Id);

        using var parser = Parse(source, "CSharp15");
        Assert.False(parser.Accepted);
        var issue = Assert.Single(parser.Issues, issue =>
            issue.Message.Contains(parserMessage, StringComparison.Ordinal));
        Assert.Equal("CSN2010", issue.Code);
        Assert.Equal(IssueCategory.Syntax, issue.Category);
        Assert.Contains(spelling, source.AsSpan(issue.Span.Start, issue.Span.Length).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("outer: while (flag) { while (flag) break outer; }", "outer")]
    [InlineData("outer: for (;;) { switch (i) { case 1: continue outer; } }", "outer")]
    [InlineData("done: switch (i) { case 1: break done; }", "done")]
    [InlineData("@if: do { continue /* comment */ @if; } while (flag);", "@if")]
    [InlineData(@"loop: while (flag) { break l\u006Fop; }", @"l\u006Fop")]
    public void Labeled_jumps_keep_the_authored_label_span(string body, string label)
    {
        string source = JumpSource(body);
        var older = RoslynOracle.Observe(source, LanguageVersion.CSharp14);
        var current = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        AssertVersionError(older);
        Assert.Empty(current.CompilationErrors);
        var oldJump = Assert.Single(older.Root.DescendantNodes().OfType<StatementSyntax>(),
            statement => statement is BreakStatementSyntax or ContinueStatementSyntax);
        var newJump = Assert.Single(current.Root.DescendantNodes().OfType<StatementSyntax>(),
            statement => statement is BreakStatementSyntax or ContinueStatementSyntax);
        Assert.Equal(oldJump.Span, newJump.Span);
        var target = Assert.Single(newJump.DescendantTokens(), token => token.RawKind == (int)SyntaxKind.IdentifierToken);
        Assert.Equal(label, target.Text);

        using var oldParser = Parse(source, "CSharp14");
        using var newParser = Parse(source, "CSharp15");
        Assert.False(oldParser.Accepted);
        AssertAccepted(newParser);
        var parserLabel = newJump is BreakStatementSyntax
            ? LabeledBreakStatementEmbeddedStatement.Create(newParser.Tree,
                Assert.Single(Nodes(newParser.Tree, LabeledBreakStatementEmbeddedStatement.Is))).Label
            : LabeledContinueStatementEmbeddedStatement.Create(newParser.Tree,
                Assert.Single(Nodes(newParser.Tree, LabeledContinueStatementEmbeddedStatement.Is))).Label;
        Assert.Equal(target.Span.Start, parserLabel.Span.Start);
        Assert.Equal(target.Span.Length, parserLabel.Span.Length);
        Assert.Equal(label, newParser.Tree.GetText(parserLabel.Index).ToString());
    }

    [Theory]
    [InlineData("break (outer);")]
    [InlineData("continue outer extra;")]
    public void Malformed_jump_operands_fail_in_both_parsers(string statement)
    {
        string source = JumpSource("outer: while (flag) { " + statement + " }");
        var roslyn = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        Assert.Contains(roslyn.SyntaxErrors, error => error.Id == "CS1002");

        using var parser = Parse(source, "CSharp15");
        Assert.False(parser.Accepted);
        Assert.Contains(parser.Issues, issue => issue.Category == IssueCategory.Syntax);
    }

    [Theory]
    [InlineData("while (flag) { break missing; }", "CS9393")]
    [InlineData("a: b: while (flag) { continue a; }", "CS9394")]
    [InlineData("sw: switch (i) { case 1: continue sw; }", "CS9394")]
    [InlineData("outer: while (flag) { void L() { break outer; } L(); }", "CS9393")]
    [InlineData("outer: while (flag) { try {} finally { continue outer; } }", "CS0157")]
    public void Jump_target_binding_errors_leave_the_syntax_tree_accepted(string body, string compilerCode)
    {
        string source = JumpSource(body);
        var roslyn = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        Assert.Empty(roslyn.SyntaxErrors);
        Assert.Contains(roslyn.CompilationErrors, error => error.Id == compilerCode);

        using var parser = Parse(source, "CSharp15");
        AssertAccepted(parser);
        Assert.Single(Nodes(parser.Tree, LabeledBreakStatementEmbeddedStatement.Is)
            .Concat(Nodes(parser.Tree, LabeledContinueStatementEmbeddedStatement.Is)));
    }

    private static (TextSpan Declaration, TextSpan This, TextSpan Parameters) IndexerSpans(SyntaxTree tree)
    {
        int node = Assert.Single(Nodes(tree, IndexerDeclarationNode.Is)
            .Concat(Nodes(tree, ExpressionBodiedIndexerMemberDeclarationExtension.Is)));
        if (IndexerDeclarationNode.Is(tree, node))
        {
            var indexer = IndexerDeclarationNode.Create(tree, node);
            return (indexer.Span, indexer.Name.Span, indexer.Parameters.Span);
        }

        var expressionIndexer = ExpressionBodiedIndexerMemberDeclarationExtension.Create(tree, node);
        return (expressionIndexer.Span, expressionIndexer.Name.Span, expressionIndexer.Parameters.Span);
    }

    private static string ExtensionSource(string receiver, string member) =>
        "public class Box { public int Value; public int Get(int i) => i; } " +
        $"public static class Extensions {{ extension({receiver}) {{ {member} }} }}";

    private static string JumpSource(string body) => "class C { void M(bool flag, int i) { " + body + " } }";
}
