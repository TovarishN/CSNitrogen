using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nitrogen;

namespace CSNitrogen.CSharp15.Oracle.Tests;

public sealed partial class CSharp15OracleTests
{
    [Fact]
    public void Collection_arguments_have_the_same_clause_span_and_keep_the_existing_CSharp14_call()
    {
        const string clause = "with(capacity: 4)";
        const string source = "using System.Collections.Generic; class C { List<int> M() => [with(capacity: 4), 1]; }";

        var oldRoslyn = RoslynOracle.Observe(source, LanguageVersion.CSharp14);
        var newRoslyn = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        AssertVersionError(oldRoslyn);
        Assert.Empty(newRoslyn.CompilationErrors);
        var oldClause = Assert.Single(oldRoslyn.Root.DescendantNodes().OfType<WithElementSyntax>());
        var newClause = Assert.Single(newRoslyn.Root.DescendantNodes().OfType<WithElementSyntax>());
        Assert.Equal(oldClause.Span, newClause.Span);
        Assert.Equal(clause, newClause.ToString());

        using var older = Parse(source, "CSharp14");
        using var current = Parse(source, "CSharp15");
        AssertAccepted(older);
        AssertAccepted(current);
        var oldCall = Assert.Single(Nodes(older.Tree, InvocationExpressionExpression.Is));
        Assert.Equal(clause, older.Tree.GetText(oldCall).ToString());
        var node = Assert.Single(Nodes(current.Tree, CollectionExpressionWithArgumentsExpression.Is));
        var argumentClause = CollectionExpressionWithArgumentsExpression.Create(current.Tree, node).ArgumentClause;
        Assert.Equal(newClause.Span.Start, argumentClause.Span.Start);
        Assert.Equal(newClause.Span.Length, argumentClause.Span.Length);
        Assert.Equal(clause, current.Tree.GetText(argumentClause.Index).ToString());
        Assert.Empty(Nodes(current.Tree, InvocationExpressionExpression.Is));
    }

    [Theory]
    [InlineData(LanguageVersion.CSharp14, "CSharp14")]
    [InlineData(LanguageVersion.CSharp15, "CSharp15")]
    public void Escaping_or_parenthesizing_with_preserves_invocation(LanguageVersion version, string profile)
    {
        const string source = "class C { static int with(int x) => x; static int[] M() => [@with(2), (with(3)), ..new[] { with(4) }]; }";
        var roslyn = RoslynOracle.Observe(source, version);
        Assert.Empty(roslyn.CompilationErrors);
        Assert.Empty(roslyn.Root.DescendantNodes().OfType<WithElementSyntax>());

        using var document = Parse(source, profile);
        AssertAccepted(document);
        Assert.Empty(Nodes(document.Tree, CollectionExpressionWithArgumentsExpression.Is));
        var expectedSpans = roslyn.Root.DescendantNodes().OfType<InvocationExpressionSyntax>()
            .Select(node => (node.Span.Start, node.Span.Length)).OrderBy(span => span.Start);
        var parserSpans = Nodes(document.Tree, InvocationExpressionExpression.Is).Select(document.Tree.Span)
            .Select(span => (span.Start, span.Length)).OrderBy(span => span.Start);
        Assert.Equal(3, expectedSpans.Count());
        Assert.Equal(expectedSpans, parserSpans);
    }

    [Fact]
    public void A_noninitial_with_clause_is_rejected_at_the_CSharp15_boundary()
    {
        const string source = "using System.Collections.Generic; class C { List<int> M() => [1, with(2)]; }";
        var roslyn = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        Assert.Empty(roslyn.SyntaxErrors);
        var error = Assert.Single(roslyn.CompilationErrors);
        Assert.Equal("CS9354", error.Id);
        Assert.Equal("with", source.Substring(error.Location.SourceSpan.Start, error.Location.SourceSpan.Length));

        using var parser = Parse(source, "CSharp15");
        Assert.False(parser.Accepted);
        Assert.Contains(parser.Issues, issue => issue.Category == IssueCategory.Syntax);
    }

    [Fact]
    public void Closed_modifier_has_the_same_source_span_on_a_record_class()
    {
        const string source = "public closed record class Shape; public record class Circle(int R) : Shape;";
        var older = RoslynOracle.Observe(source, LanguageVersion.CSharp14);
        var current = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        AssertVersionError(older);
        Assert.Empty(current.CompilationErrors);
        var token = Assert.Single(Assert.Single(current.Root.Members.OfType<RecordDeclarationSyntax>(),
            record => record.Identifier.ValueText == "Shape").Modifiers, token => token.RawKind == (int)SyntaxKind.ClosedKeyword);

        using var oldParser = Parse(source, "CSharp14");
        using var newParser = Parse(source, "CSharp15");
        Assert.False(oldParser.Accepted);
        AssertAccepted(newParser);
        var modifier = ClosedModifierModifier.Create(newParser.Tree,
            Assert.Single(Nodes(newParser.Tree, ClosedModifierModifier.Is)));
        Assert.Equal(token.Span.Start, modifier.Keyword.Span.Start);
        Assert.Equal(token.Span.Length, modifier.Keyword.Span.Length);
    }

    [Fact]
    public void Closed_field_type_records_the_existing_CSharp15_compatibility_difference()
    {
        const string source = "class @closed {} class C { closed field; }";
        var older = RoslynOracle.Observe(source, LanguageVersion.CSharp14);
        var current = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        Assert.Empty(older.CompilationErrors);
        var field = Assert.Single(older.Root.DescendantNodes().OfType<FieldDeclarationSyntax>());
        Assert.Contains(current.SyntaxErrors, error => error.Id == "CS1519");

        using var oldParser = Parse(source, "CSharp14");
        using var newParser = Parse(source, "CSharp15");
        AssertAccepted(oldParser);
        AssertAccepted(newParser);
        var oldNode = Assert.Single(Nodes(oldParser.Tree, FieldDeclarationNode.Is));
        var newNode = Assert.Single(Nodes(newParser.Tree, FieldDeclarationNode.Is));
        Assert.Equal(field.Span.Start, oldParser.Tree.Span(oldNode).Start);
        Assert.Equal(oldParser.Tree.GetText(oldNode).ToString(), newParser.Tree.GetText(newNode).ToString());
        Assert.Empty(Nodes(newParser.Tree, ClosedModifierModifier.Is));
    }

    [Fact]
    public void A_union_declaration_exposes_the_same_case_type_spans()
    {
        const string source = "public union Choice(int, string);";
        var older = RoslynOracle.Observe(source, LanguageVersion.CSharp14);
        var current = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        Assert.NotEmpty(older.SyntaxErrors);
        Assert.Empty(older.Root.DescendantNodes().OfType<UnionDeclarationSyntax>());
        Assert.Empty(current.CompilationErrors);
        var roslynUnion = Assert.Single(current.Root.Members.OfType<UnionDeclarationSyntax>());

        using var oldParser = Parse(source, "CSharp14");
        using var newParser = Parse(source, "CSharp15");
        Assert.False(oldParser.Accepted);
        AssertAccepted(newParser);
        var parsedUnion = UnionDeclarationNode.Create(newParser.Tree,
            Assert.Single(Nodes(newParser.Tree, UnionDeclarationNode.Is)));
        Assert.Equal(roslynUnion.Identifier.ValueText, newParser.Tree.GetText(parsedUnion.Name.Index).ToString());
        var roslynTypes = roslynUnion.DescendantNodes().OfType<PredefinedTypeSyntax>().ToArray();
        Assert.Equal(2, roslynTypes.Length);
        var parserTypes = parsedUnion.Cases.Value.Types;
        Assert.Equal(roslynTypes.Length, parserTypes.Count);
        for (int i = 0; i < roslynTypes.Length; i++)
        {
            Assert.Equal(roslynTypes[i].Span.Start, parserTypes[i].Span.Start);
            Assert.Equal(roslynTypes[i].Span.Length, parserTypes[i].Span.Length);
        }
    }

    [Fact]
    public void Union_reclassifies_an_unescaped_field_type_in_CSharp15()
    {
        const string source = "class @union {} class C { union Field; @union Escaped; }";
        var older = RoslynOracle.Observe(source, LanguageVersion.CSharp14);
        var current = RoslynOracle.Observe(source, LanguageVersion.CSharp15);
        Assert.Empty(older.CompilationErrors);
        Assert.Equal(2, older.Root.DescendantNodes().OfType<FieldDeclarationSyntax>().Count());
        var roslynUnion = Assert.Single(current.Root.DescendantNodes().OfType<UnionDeclarationSyntax>());
        var error = Assert.Single(current.CompilationErrors);
        Assert.Equal("CS9370", error.Id);

        using var oldParser = Parse(source, "CSharp14");
        using var newParser = Parse(source, "CSharp15");
        AssertAccepted(oldParser);
        Assert.False(newParser.Accepted);
        Assert.Equal(2, Nodes(oldParser.Tree, FieldDeclarationNode.Is).Count());
        Assert.Single(Nodes(newParser.Tree, FieldDeclarationNode.Is));
        var parsedUnion = UnionDeclarationNode.Create(newParser.Tree,
            Assert.Single(Nodes(newParser.Tree, UnionDeclarationNode.Is)));
        Assert.Equal(roslynUnion.Identifier.Span.Start, parsedUnion.Name.Span.Start);
        var issue = Assert.Single(newParser.Issues);
        Assert.Equal(IssueCategory.Syntax, issue.Category);
        Assert.Equal(parsedUnion.Name.Span, issue.Span);
    }

    private static void AssertVersionError(Observation observation)
    {
        Assert.Empty(observation.SyntaxErrors);
        Assert.Equal("CS9327", Assert.Single(observation.CompilationErrors).Id);
    }

    private static void AssertAccepted(ParseDocument document) =>
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "oracle.cs", []));

    private static IEnumerable<int> Nodes(SyntaxTree tree, Func<SyntaxTree, int, bool> predicate) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => predicate(tree, node));
}
