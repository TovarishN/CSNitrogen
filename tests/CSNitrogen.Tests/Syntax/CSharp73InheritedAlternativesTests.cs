using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp73InheritedAlternativesTests
{
    private static readonly JsonElement Crosswalk = Read("Corpus/CSharp7/candidate-crosswalk.json");

    private static readonly (string Earlier, string Later)[] Matches =
        Crosswalk.GetProperty("changedBodies").EnumerateArray()
            .SelectMany(row => row.GetProperty("matchingAlternatives").EnumerateArray())
            .Select(pair => (pair[0].GetString()!, pair[1].GetString()!))
            .ToArray();

    private static readonly IReadOnlyDictionary<string, (string Domain, string Id)> SixthWitnesses =
        Read("Corpus/CSharp6/alternative-witness-matrix.json").GetProperty("cases").EnumerateArray()
            .ToDictionary(row => row.GetProperty("id").GetString()!,
                row => (row.GetProperty("domain").GetString()!, row.GetProperty("witnessId").GetString()!),
                StringComparer.Ordinal);

    private static readonly Regex AnnexSymbol = new(@"'(?:\\.|[^'\\])*'|(?<rule>[A-Za-z_][A-Za-z_0-9]*)");
    private static readonly (string Earlier, string Later, int Distance, string Dependencies)[] UnchangedAlternatives =
        GetUnchangedAlternatives().ToArray();

    [Fact]
    public void Unchanged_alternatives_are_partitioned_by_shortest_path_to_a_changed_rule()
    {
        Assert.Equal(945, UnchangedAlternatives.Length);
        Assert.Equal(UnchangedAlternatives.Length, UnchangedAlternatives.Select(row => row.Earlier).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(UnchangedAlternatives.Length, UnchangedAlternatives.Select(row => row.Later).Distinct(StringComparer.Ordinal).Count());

        int[] expectedCounts = [496, 50, 119, 127, 97, 43, 13];
        int[] actualCounts = UnchangedAlternatives.GroupBy(row => row.Distance)
            .OrderBy(group => group.Key).Select(group => group.Count()).ToArray();
        Assert.Equal(Enumerable.Range(0, expectedCounts.Length),
            UnchangedAlternatives.Select(row => row.Distance).Distinct().Order());
        Assert.Equal(expectedCounts, actualCounts);
    }

    public static IEnumerable<object[]> ChangedDependencyCases() =>
        UnchangedAlternatives.Where(row => row.Distance > 0)
            .Select(row => new object[] { row.Earlier, row.Later, row.Distance, row.Dependencies });

    [Theory]
    [MemberData(nameof(ChangedDependencyCases))]
    public void Unchanged_alternative_with_changed_dependency_retains_its_predecessor_witness(
        string earlier, string later, int distance, string dependencies)
    {
        if (later == "A:2659:positional_argument/1")
        {
            CheckAttributeArgumentVersionBoundary();
            return;
        }

        if (later == "A:1739:goto_statement/2")
        {
            using var valid = Parse("class C{void M(int x){switch(x){case 0:goto case 1;case 1:break;}}}", "CSharp7_3");
            AssertObservation(valid, "goto case 1;", "JumpStatement");
            using var outside = Parse("class C{object M(){goto case 1;}}", "CSharp7_3");
            Assert.False(outside.Accepted);
            Assert.Contains(outside.Issues, issue => issue.Code == "CSN2090");
            return;
        }

        var witness = SixthWitnesses[earlier];
        CSharp6AlternativeMatrixTests.RunWitness(
            $"{later} (distance {distance} via {dependencies})", witness.Domain, witness.Id, "CSharp7_3");
    }

    [Theory]
    [InlineData("class C { object M() => F(in x); }",
        "F(in x)", "InvocationExpression", "in x", "Argument")]
    [InlineData("class C { void M() { switch(x) { case int n: break; } } }",
        "case int n: break;", "SwitchSection", "case int n:", "PatternSwitchLabel")]
    [InlineData("class C { ref int M() { return ref x; } }",
        "ref int M() { return ref x; }", "MethodDeclaration", "return ref x;", "RefReturnStatement")]
    [InlineData("class C { object M() => F(0B__1_0u); }",
        "F(0B__1_0u)", "InvocationExpression", "0B__1_0u", "LeadingSeparatorNumericLiteralExpression")]
    [InlineData("class C<T> where T : unmanaged {}",
        "where T : unmanaged", "ConstraintClause", "unmanaged", "UnmanagedConstraintCandidate")]
    [InlineData("class C { void M() { switch(x) { case int n when n > 0: break; } } }",
        "switch(x) { case int n when n > 0: break; }", "SwitchStatement", "case int n when n > 0:", "PatternSwitchLabel")]
    [InlineData("class C { void M() { if (x is int n) {} } }",
        "if (x is int n) {}", "IfStatement", "x is int n", "IsPatternExpression")]
    [InlineData("class C { void M() { while (F(in x)) {} } }",
        "while (F(in x)) {}", "WhileStatement", "in x", "Argument")]
    public void New_child_syntax_is_nested_under_the_expected_outer_node(
        string source, string outerText, string outerKind, string innerText, string innerKind)
    {
        using var document = Parse(source, "CSharp7_3");
        int outer = AssertObservation(document, outerText, outerKind);
        int inner = AssertObservation(document, innerText, innerKind);

        for (int ancestor = document.Tree.Parent(inner); ancestor >= 0; ancestor = document.Tree.Parent(ancestor))
        {
            if (ancestor == outer)
                return;
        }

        Assert.Fail($"{innerKind} was not nested under {outerKind}.");
    }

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

    private static void CheckAttributeArgumentVersionBoundary()
    {
        const string neighboringSource = "/*𐐀*/[A(x:1,2)]class C{}";
        using var older = Parse(neighboringSource, "CSharp7_1");
        Assert.False(older.Accepted);
        Assert.Contains(older.Issues, issue => issue.Code == "CSN2040");

        using var first = Parse(neighboringSource, "CSharp7_2");
        using var current = Parse(neighboringSource, "CSharp7_3");
        AssertObservation(first, "2", "PositionalAttributeArgument");
        AssertObservation(current, "x:1", "PositionalAttributeArgument");
        AssertObservation(current, "2", "PositionalAttributeArgument");

        using var malformed = Parse("/*𐐀*/[A(x:1,)]class C{}", "CSharp7_3");
        Assert.False(malformed.Accepted);
    }

    private static IEnumerable<(string Earlier, string Later, int Distance, string Dependencies)> GetUnchangedAlternatives()
    {
        var indexPath = Path.Combine(AppContext.BaseDirectory, "Corpus/CSharp7/standard-index.json");
        var indexBytes = File.ReadAllBytes(indexPath);
        Assert.Equal(Crosswalk.GetProperty("seventhIndexSha256").GetString(),
            Convert.ToHexStringLower(SHA256.HashData(indexBytes)));
        using var index = JsonDocument.Parse(indexBytes);
        var productions = index.RootElement.GetProperty("productions").EnumerateArray()
            .ToDictionary(rule => rule.GetProperty("id").GetString()!, StringComparer.Ordinal);
        var references = productions.Values.SelectMany(rule => rule.GetProperty("alternatives").EnumerateArray())
            .ToDictionary(AlternativeId, ReadReferences, StringComparer.Ordinal);
        var parents = productions.Values
            .SelectMany(rule => rule.GetProperty("alternatives").EnumerateArray()
                .SelectMany(alternative => references[AlternativeId(alternative)])
                .Distinct(StringComparer.Ordinal)
                .Select(child => (Child: child, Parent: rule.GetProperty("name").GetString()!)))
            .ToLookup(edge => edge.Child, edge => edge.Parent, StringComparer.Ordinal);
        var changedNames = Crosswalk.GetProperty("changedBodies").EnumerateArray()
            .Select(row => productions[row.GetProperty("to").GetString()!].GetProperty("name").GetString()!);
        var distances = changedNames.ToDictionary(name => name, _ => 0, StringComparer.Ordinal);
        var pending = new Queue<string>(distances.Keys);
        while (pending.TryDequeue(out var child))
        {
            foreach (var parent in parents[child])
            {
                if (distances.TryAdd(parent, distances[child] + 1))
                    pending.Enqueue(parent);
            }
        }

        foreach (var pair in Crosswalk.GetProperty("identicalBodies").EnumerateArray())
        {
            var previousId = pair[0].GetString()!;
            var currentRule = productions[pair[1].GetString()!];
            foreach (var alternative in currentRule.GetProperty("alternatives").EnumerateArray())
            {
                var later = AlternativeId(alternative);
                var children = references[later].Where(distances.ContainsKey).ToArray();
                var earlier = $"{previousId}/{alternative.GetProperty("ordinal").GetInt32()}";
                if (children.Length == 0)
                {
                    yield return (earlier, later, 0, "");
                    continue;
                }

                int distance = children.Min(child => distances[child]) + 1;
                var closest = children.Where(child => distances[child] == distance - 1).Order(StringComparer.Ordinal);
                yield return (earlier, later, distance, string.Join(", ", closest));
            }
        }
    }

    private static string AlternativeId(JsonElement alternative) => alternative.GetProperty("id").GetString()!;

    private static string[] ReadReferences(JsonElement alternative) =>
        AnnexSymbol.Matches(alternative.GetProperty("text").GetString()!)
            .Select(match => match.Groups["rule"].Value)
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    private static int AssertObservation(ParseDocument document, string focus, string kind)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        int start = document.OriginalText.IndexOf(focus, StringComparison.Ordinal);
        Assert.True(start >= 0);
        return Assert.Single(Enumerable.Range(0, tree.NodeCount), index =>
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
