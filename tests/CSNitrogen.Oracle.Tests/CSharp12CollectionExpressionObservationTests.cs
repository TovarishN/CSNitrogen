using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nitrogen;
using SyntaxNode = Microsoft.CodeAnalysis.SyntaxNode;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp12CollectionExpressionObservationTests
{
    private static readonly CSharpParseOptions Options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12);

    [Theory]
    [InlineData("[]")]
    [InlineData("[1, ..xs,]")]
    [InlineData("[..x ? y : z]")]
    [InlineData("[(..x), 0..x]")]
    [InlineData("flag ? [a] : [b]")]
    [InlineData("item?[index]")]
    [InlineData("flag ? [a][b] : [c]")]
    [InlineData("flag ? [a].M() : [c]")]
    [InlineData("flag ? item?[index] : [a]")]
    [InlineData("flag ? (item?[index]) : [a]")]
    [InlineData("flag ? x ? [a] : [b] : [c]")]
    [InlineData("flag ? x ? [a] : [b] + obj?[i] : [z]")]
    [InlineData("flag ? F(x ? obj?[0] : [b])?[i] : [z]")]
    [InlineData("flag ? x?[a] + y?[b] : [c]")]
    [InlineData("flag ? x = item?[a] : [c]")]
    [InlineData("flag ? F(x => x ? [a] : [b])?[i] : [z]")]
    [InlineData("flag ? F(static x => x ? [a] : [b])?[i] : [z]")]
    [InlineData("flag ? F(delegate { return x ? [a] : [b]; })?[i] : [z]")]
    [InlineData("flag ? F($\"{(x ? [a] : [b])}\")?[i] : [z]")]
    [InlineData("flag ? F($\"\"\"{(x ? [a] : [b])}\"\"\")?[i] : [z]")]
    [InlineData("flag ? item?[i] : throw e")]
    [InlineData("[[1], ..[2, 3]]")]
    [InlineData("value is [_, ..]")]
    [InlineData("value is T ? [] : [a]")]
    [InlineData("value is T?[]")]
    [InlineData("(x as T) ? [a] : [b]")]
    [InlineData("x as T ? ([a]) : [b]")]
    [InlineData("x as T? ? [a] : [b]")]
    [InlineData("x as T* ? [a] : [b]")]
    [InlineData("x as T ?? [a]")]
    [InlineData("flag ? x?.Y?[a] : [b]")]
    [InlineData("ok && (x as T) ? [a] : [b]")]
    [InlineData("value is T ? [A] () => F() : G()")]
    [InlineData("a[b..]")]
    [InlineData("(T)[a]")]
    [InlineData("(int[])[1]")]
    [InlineData("[A] () => F()")]
    [InlineData("value switch { _ when M([x => x]) => [2], _ => [] }")]
    [InlineData("value switch { _ when (f ? obj?[0] : [1]) => [2], _ => [] }")]
    public void Accepted_expressions_match_Roslyn_typed_spans(string expression) =>
        AssertAccepted("class C { object M() => " + expression + "; }");

    [Theory]
    [InlineData("[A] void Local() {}")]
    [InlineData("[A].M();")]
    public void Brackets_distinguish_attributes_from_collection_receivers(string statement) =>
        AssertAccepted("class C { void M() { " + statement + " } }");

    [Theory]
    [InlineData("[..]")]
    [InlineData("[...items]")]
    [InlineData("[1,,2]")]
    [InlineData("new() { [1] }")]
    [InlineData("x as T ? [a] : [b]")]
    [InlineData("x as T ? [] : [b]")]
    [InlineData("x as T[] ? [a] : [b]")]
    [InlineData("flag ? x?[a] + y ? [b] : [c] : [z]")]
    [InlineData("flag ? F(x ? [a] : [b])?[i] : [z]")]
    [InlineData("value switch { _ when f ? obj?[0] : [1] => [2], _ => [] }")]
    public void Malformed_collection_contexts_are_rejected(string expression)
    {
        string source = "class C { object M() => " + expression + "; }";
        Assert.Contains(CSharpSyntaxTree.ParseText(source, Options).GetDiagnostics(), d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        using var candidate = CSharpParser.Parse(Request(source));
        Assert.False(candidate.Accepted);
    }

    [Theory]
    [InlineData("new() { [1] = 2 }", 1, 0)]
    [InlineData("new() { ([1]) }", 0, 1)]
    public void Braces_preserve_indexed_members_and_collection_values(string expression, int indexedMembers, int collections)
    {
        string source = "class C { C M() => " + expression + "; }";
        AssertAccepted(source);
        using var candidate = CSharpParser.Parse(Request(source));
        Assert.Equal(indexedMembers, Nodes(candidate.Tree, "IndexInitializer").Length);
        Assert.Equal(collections, Nodes(candidate.Tree, "CollectionExpression").Length);
    }

    [Theory]
    [InlineData("CSharp11", false)]
    [InlineData("CSharp12", true)]
    [InlineData("CSharp13", true)]
    [InlineData("CSharp14", true)]
    public void Collection_expressions_follow_the_selected_version(string profile, bool supported)
    {
        using var candidate = CSharpParser.Parse(Request("class C { object M() => [1, ..items]; }", profile));
        Assert.Equal(supported, candidate.Accepted);
        if (supported)
            Assert.Single(Nodes(candidate.Tree, "CollectionExpression"));
    }

    [Fact]
    public void Incremental_edit_switches_the_interpretation_of_question_bracket()
    {
        const string before = "class C { object M() => flag ? item?[index] : [a]; } class D { int P => 1; }";
        const string after = "class C { object M() => flag ? [index] : [a]; } class D { int P => 1; }";
        using var first = CSharpParser.ParseIncremental(Request(before));
        using var edited = CSharpParser.Reparse(first, Request(after), [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(Request(after));
        Assert.True(first.Accepted);
        Assert.True(edited.Accepted);
        Assert.Equal(fresh.Issues, edited.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(edited.Tree));
        Assert.True(edited.ReusedNodes > 0);
        Assert.Single(Nodes(first.Tree, "NullConditionalElementAccess"));
        Assert.Empty(Nodes(edited.Tree, "NullConditionalElementAccess"));
        Assert.Equal(2, Nodes(edited.Tree, "CollectionExpression").Length);
    }

    private static void AssertAccepted(string source)
    {
        var oracle = CSharpSyntaxTree.ParseText(source, Options);
        Assert.DoesNotContain(oracle.GetDiagnostics(), item => item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        using var candidate = CSharpParser.Parse(Request(source));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues.Select(issue => issue.Message)));
        var expected = oracle.GetRoot().DescendantNodes().ToArray();
        AssertSpans<CollectionExpressionSyntax>(expected, candidate.Tree, "CollectionExpression");
        AssertSpans<SpreadElementSyntax>(expected, candidate.Tree, "SpreadElement");
        AssertSpans<ConditionalExpressionSyntax>(expected, candidate.Tree, "ConditionalExpression", "ConditionalExpressionWithElementAccess");
        AssertSpans<ListPatternSyntax>(expected, candidate.Tree, "ListPattern");
        var expectedAccesses = expected.OfType<ElementBindingExpressionSyntax>().Count();
        Assert.Equal(expectedAccesses, Nodes(candidate.Tree, "NullConditionalElementAccess").Length);
    }

    private static void AssertSpans<T>(SyntaxNode[] oracle, Nitrogen.SyntaxTree candidate, params string[] kinds) where T : SyntaxNode
    {
        var expected = oracle.OfType<T>().Select(node => (node.SpanStart, node.Span.Length)).Order().ToArray();
        var actual = Nodes(candidate, kinds).Select(node =>
        {
            var span = candidate.Span(node);
            return (span.Start, span.Length);
        }).Order().ToArray();
        Assert.Equal(expected, actual);
    }

    private static int[] Nodes(Nitrogen.SyntaxTree tree, params string[] kinds) => Enumerable.Range(0, tree.NodeCount)
        .Where(node => kinds.Contains(tree.Language!.GetKindName(tree.Kind(node)), StringComparer.Ordinal)).ToArray();

    private static ParseRequest Request(string source, string profile = "CSharp12") => new(source, profile, "collections.cs", []);
}
