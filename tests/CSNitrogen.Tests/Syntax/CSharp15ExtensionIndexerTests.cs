using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp15ExtensionIndexerTests
{
    [Theory]
    [InlineData("public int this[int i] => box.Get(i);")]
    [InlineData("public int this[int i] { get => box.Get(i); private set { } }")]
    [InlineData("public int this[int i] { set {} }")]
    [InlineData("public ref int this[int i] => ref box.Value;")]
    [InlineData("public ref readonly int this[int i] { get { return ref box.Value; } }")]
    [InlineData("[System.Runtime.CompilerServices.IndexerName(\"Pick\")] public int this[int i] => i;")]
    [InlineData("public int this[scoped ReadOnlySpan<int> i] => i.Length;")]
    [InlineData("public int this[params string[] items] => items.Length;")]
    [InlineData("public int this[in int i] => i;")]
    [InlineData("public extern int this[int i] { get; set; }")]
    public void Extension_indexer_acceptance_is_versioned(string member)
    {
        using var older = Parse("Box box", member, "CSharp14");
        using var newer = Parse("Box box", member);

        Assert.False(older.Accepted);
        var issue = Assert.Single(older.Issues);
        Assert.Equal(IssueCategory.UnavailableFeature, issue.Category);
        Assert.Equal("Extension indexers require C# 15.", issue.Message);
        Assert.Contains("this[", older.OriginalText.Substring(issue.Span.Start, issue.Span.Length), StringComparison.Ordinal);
        Assert.True(newer.Accepted, string.Join(" | ", newer.Issues));
    }

    [Fact]
    public void Existing_typed_views_keep_receiver_parameters_accessors_and_body_spans()
    {
        using var document = Parse("Box box",
            "public int this[int index] { get => box.Get(index); } public ref int this[long index] => ref box.Value;");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var block = ExtensionBlockNode.Create(tree, Assert.Single(Nodes(tree, ExtensionBlockNode.Is)));
        Assert.Equal("box", tree.GetText(block.Receiver.Name.Value.Index).ToString());
        var blockIndexer = IndexerDeclarationNode.Create(tree, block.Members[0].Body.Index);
        Assert.Equal("[int index]", tree.GetText(blockIndexer.Parameters.Index).ToString());
        Assert.Equal("get", tree.GetText(blockIndexer.Accessors[0].Keyword.Index).ToString());
        var expressionIndexer = ExpressionBodiedIndexerMemberDeclarationExtension.Create(tree, block.Members[1].Body.Index);
        Assert.True(expressionIndexer.Ref.HasValue);
        Assert.Equal("=> ref box.Value;", tree.GetText(expressionIndexer.Body.Index).ToString());
    }

    [Theory]
    [InlineData("Box", "public int this[int i] => i;", "requires a named receiver", "this[int i]")]
    [InlineData("Box box", "public static int this[int i] => i;", "cannot be static", "static")]
    [InlineData("Box box", "int I.this[int i] => i;", "cannot explicitly implement", "I.this[int i]")]
    [InlineData("Box box", "public int this[int i] { get => i; init {} }", "cannot declare an init accessor", "init")]
    [InlineData("Box box", "public int this[int i] { get => i; protected internal set {} }", "accessor cannot be protected", "protected internal")]
    [InlineData("Box box", "public ref int this[int i] { get => ref box.Value; set {} }", "cannot have a set accessor", "set")]
    [InlineData("Box box", "public int this[int i] { get => i; get => i; }", "accessor kind can occur only once", "get")]
    [InlineData("Box box", "public int this[int i] { get; }", "requires a body", ";")]
    [InlineData("Box box", "public extern int this[int i] => i;", "cannot have a body", "=> i;")]
    [InlineData("Box box", "public extern int this[int i] { get => i; }", "cannot have a body", "=> i;")]
    [InlineData("Box box", "public int this[ref int i] => i;", "cannot have ref or out modifiers", "ref int i")]
    public void Extension_indexer_reports_source_local_restrictions(
        string receiver, string member, string message, string spelling)
    {
        using var document = Parse(receiver, member);
        Assert.False(document.Accepted);
        var issue = Assert.Single(document.Issues, candidate =>
            candidate.Message.Contains(message, StringComparison.OrdinalIgnoreCase));
        Assert.Equal("CSN2010", issue.Code);
        Assert.Contains(spelling, document.OriginalText.Substring(issue.Span.Start, issue.Span.Length), StringComparison.Ordinal);
    }

    [Fact]
    public void Capability_reuses_the_existing_grammar_and_requires_extension_members()
    {
        const string feature = "csharp15.extension-indexers";
        var older = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        var current = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp15").Profile);
        Assert.DoesNotContain(feature, older.Features);
        Assert.Contains(feature, current.Features);
        Assert.DoesNotContain("csharp-15.0.extension-indexers", current.MissingFeatures);
        Assert.Empty(Assert.Single(FeatureCatalog.Implemented, definition => definition.Id == feature).Grammars);
        var incomplete = ProfileResolver.ResolveCustom("incomplete", [feature]);
        Assert.Null(incomplete.Profile);
        Assert.Contains(incomplete.Issues, issue =>
            issue.Code == "missing-requirement" && issue.Message.Contains("'csharp14.extension-members'", StringComparison.Ordinal));
    }

    private static ParseDocument Parse(string receiver, string member, string profile = "CSharp15") =>
        CSharpParser.Parse(new($"public static class Extensions {{ extension({receiver}) {{ {member} }} }}",
            profile, "extension-indexers.cs", []));

    private static IEnumerable<int> Nodes(SyntaxTree tree, Func<SyntaxTree, int, bool> predicate) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => predicate(tree, node));
}
