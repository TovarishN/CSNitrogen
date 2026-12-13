using System.Text.Json;
using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp73InheritedAlternativesTests
{
    private static readonly (string Earlier, string Later)[] Matches =
        Read("Corpus/CSharp7/candidate-crosswalk.json").GetProperty("changedBodies").EnumerateArray()
            .SelectMany(row => row.GetProperty("matchingAlternatives").EnumerateArray())
            .Select(pair => (pair[0].GetString()!, pair[1].GetString()!))
            .ToArray();

    private static readonly IReadOnlyDictionary<string, (string Domain, string Id)> SixthWitnesses =
        Read("Corpus/CSharp6/alternative-witness-matrix.json").GetProperty("cases").EnumerateArray()
            .ToDictionary(row => row.GetProperty("id").GetString()!,
                row => (row.GetProperty("domain").GetString()!, row.GetProperty("witnessId").GetString()!),
                StringComparer.Ordinal);

    [Fact]
    public void Matched_alternatives_in_changed_rules_have_unique_predecessor_witnesses()
    {
        Assert.Equal(130, Matches.Length);
        Assert.Equal(Matches.Length, Matches.Select(match => match.Earlier).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Matches.Length, Matches.Select(match => match.Later).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(Matches.Length, Matches.Select(match => SixthWitnesses[match.Earlier]).Distinct().Count());
    }

    public static IEnumerable<object[]> Cases() =>
        Matches.Select(match => new object[] { match.Earlier, match.Later });

    [Theory]
    [MemberData(nameof(Cases))]
    public void Matched_alternatives_retain_the_predecessor_witness(string earlier, string later)
    {
        var witness = SixthWitnesses[earlier];
        CSharp6AlternativeMatrixTests.RunWitness(later, witness.Domain, witness.Id, "CSharp7_3");
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is int; }", "x is int", "IsExpression")]
    [InlineData("class C { object M(object x) => x as C; }", "x as C", "AsExpression")]
    [InlineData("class C { object M(bool b) => b ? x : y; }", "b ? x : y", "ConditionalExpression")]
    [InlineData("class C { void M() { x >>= y; } }", "x >>= y", "AssignmentExpression")]
    [InlineData("class C { object M() => F(x); }", "x", "Argument")]
    public void Added_alternatives_preserve_neighboring_expression_shapes(string source, string focus, string kind)
    {
        using var older = Parse(source, "CSharp6");
        using var newer = Parse(source, "CSharp7_3");
        AssertObservation(older, focus, kind);
        AssertObservation(newer, focus, kind);
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is int n; }", "x is int n", "IsPatternExpression")]
    [InlineData("class C { ref int M(bool b) => ref (b ? ref x : ref y); }", "b ? ref x : ref y", "RefConditionalExpression")]
    [InlineData("class C { void M() { x = ref y; } }", "x = ref y", "RefAssignmentExpression")]
    public void New_expression_forms_use_the_seventh_edition_alternative(string source, string focus, string kind)
    {
        using var older = Parse(source, "CSharp6");
        using var newer = Parse(source, "CSharp7_3");
        Assert.False(older.Accepted);
        AssertObservation(newer, focus, kind);
    }

    private static void AssertObservation(ParseDocument document, string focus, string kind)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        int start = document.OriginalText.IndexOf(focus, StringComparison.Ordinal);
        Assert.True(start >= 0);
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), index =>
            tree.Language!.GetKindName(tree.Kind(index)) == kind &&
            tree.Span(index).Start == start && tree.Span(index).Length == focus.Length);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "inherited-annex.cs", []));

    private static JsonElement Read(string relativePath)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, relativePath)));
        return document.RootElement.Clone();
    }
}
