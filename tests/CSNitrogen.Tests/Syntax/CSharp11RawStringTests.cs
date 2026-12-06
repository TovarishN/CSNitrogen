using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp11RawStringTests
{
    [Theory]
    [InlineData(3, 1)]
    [InlineData(17, 4)]
    [InlineData(257, 65)]
    public void Counted_delimiters_preserve_typed_holes_and_authored_spans(int quoteWidth, int braceWidth)
    {
        string quotes = new('"', quoteWidth);
        string opener = new('{', braceWidth);
        string closer = new('}', braceWidth);
        string literal = new string('$', braceWidth) + quotes + "🙂" + opener + "1+2,8:000" + closer + quotes;
        string source = "class C { string P => " + literal + "; }";

        using var result = CSharpParser.Parse(Request(source));
        Assert.True(result.Accepted, string.Join(" | ", result.Issues));
        var tree = result.Tree;
        var raw = RawInterpolatedStringExpressionExpression.Create(tree, Assert.Single(Nodes(tree,
            node => RawInterpolatedStringExpressionExpression.Is(tree, node))));
        var hole = RawInterpolatedStringExpression_HoleNode.Create(tree, Assert.Single(Nodes(tree,
            node => RawInterpolatedStringExpression_HoleNode.Is(tree, node))));
        var format = RawInterpolatedStringExpression_FormatTailNode.Create(tree, hole.Tail.Index);

        Assert.Equal(literal, tree.GetText(raw.Index).ToString());
        Assert.Equal(source.IndexOf(literal, StringComparison.Ordinal), tree.Span(raw.Index).Start);
        Assert.Equal(quotes, tree.GetText(raw.Open.Index).ToString());
        Assert.Equal(opener, tree.GetText(hole.Open.Index).ToString());
        Assert.Equal(closer, tree.GetText(format.Close.Index).ToString());
        Assert.True(AddExpressionExpression.Is(tree, hole.Expression.Index));
        Assert.True(hole.Alignment.HasValue);
        Assert.Equal("000", tree.GetText(format.Format.Value.Index).ToString());
    }

    [Fact]
    public void Nested_raw_owners_and_repeated_holes_are_independent()
    {
        const string inner = "$\"\"\"{1+2}\"\"\"";
        const string literal = "$$\"\"\"\"\"left{{{" + inner + "}}}right{{3+4}}\"\"\"\"\"";
        using var result = CSharpParser.Parse(Request("class C { string P => " + literal + "; }"));
        Assert.True(result.Accepted, string.Join(" | ", result.Issues));
        var tree = result.Tree;
        var owners = Nodes(tree, node => RawInterpolatedStringExpressionExpression.Is(tree, node)).ToArray();
        Assert.Equal(2, owners.Length);
        Assert.Contains(owners, node => tree.GetText(node).SequenceEqual(inner));
        Assert.Contains(owners, node => tree.GetText(node).SequenceEqual(literal));
        Assert.Equal(3, Nodes(tree, node => RawInterpolatedStringExpression_HoleNode.Is(tree, node)).Count());
    }

    [Fact]
    public void A_multiline_literal_preserves_directive_spelling_and_outside_directives()
    {
        const string source = "class C { string P => \"\"\"\r\n    #if literal\r\n    \"\"\";\r\n#if ON\r\nint Field;\r\n#endif\r\n}";
        using var result = CSharpParser.Parse(Request(source));
        Assert.True(result.Accepted, string.Join(" | ", result.Issues));
        Assert.Equal(new[] { "if", "endif" }, result.Directives.Select(d => d.Kind));
        Assert.Equal("ON", result.Directives[0].Argument);
        var tree = result.Tree;
        var layout = RawPlain_MultiLineNode.Create(tree, Assert.Single(Nodes(tree, n => RawPlain_MultiLineNode.Is(tree, n))));
        Assert.Equal("    #if literal", tree.GetText(layout.Content.Value.Index).ToString());
        Assert.Equal("\r\n    ", tree.GetText(layout.ClosingLine.Index).ToString());
    }

    [Theory]
    [InlineData("    #if literal", "    #endif", true)]
    [InlineData("    #if literal", "    #if changed", true)]
    [InlineData("    \"\"\";", "    \"\"\"\";", false)]
    [InlineData("    #if literal", " #if literal", false)]
    public void Raw_string_edits_match_fresh_trees_diagnostics_and_directive_masks(string oldText, string newText, bool valid)
    {
        const string before = "class C {\n string P => \"\"\"\n    #if literal\n    \"\"\";\n#if ON\nint Field;\n#endif\n}";
        string after = before.Replace(oldText, newText, StringComparison.Ordinal);
        using var initial = CSharpParser.ParseIncremental(Request(before));
        Assert.True(initial.Accepted, string.Join(" | ", initial.Issues));

        using var changed = CSharpParser.Reparse(initial, Request(after), [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(Request(after));
        Assert.Equal(valid, changed.Accepted);
        Assert.Equal(fresh.MaskedText, changed.MaskedText);
        Assert.Equal(fresh.Directives, changed.Directives);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
    }

    private static IEnumerable<int> Nodes(SyntaxTree tree, Func<int, bool> predicate) =>
        Enumerable.Range(0, tree.NodeCount).Where(predicate);

    private static ParseRequest Request(string source) => new(source, "CSharp11", "raw-strings.cs", ["ON"]);
}
