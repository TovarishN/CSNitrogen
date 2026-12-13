using System.Security.Cryptography;
using System.Text.Json;
using CSNitrogen.Parsing;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp73AnnexDeltaTests
{
    private static readonly string Corpus = Path.Combine(AppContext.BaseDirectory, "Corpus", "CSharp7");
    private static readonly WitnessSet Witnesses =
        JsonSerializer.Deserialize<WitnessSet>(
            File.ReadAllText(Path.Combine(Corpus, "seventh-edition-delta-witnesses.json")),
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase })!;

    public sealed record Witness(string Name, string[] Alternatives, string Positive, string Negative, string[] Kinds)
    {
        public override string ToString() => Name;
    }

    private sealed record WitnessSet(int SchemaVersion, string Profile, string CrosswalkSha256, Witness[] Cases);

    [Fact]
    public void Witnesses_cover_each_flagged_alternative_exactly_once()
    {
        var crosswalkBytes = File.ReadAllBytes(Path.Combine(Corpus, "candidate-crosswalk.json"));
        Assert.Equal(1, Witnesses.SchemaVersion);
        Assert.Equal("CSharp7_3", Witnesses.Profile);
        Assert.Equal(Witnesses.CrosswalkSha256, Convert.ToHexStringLower(SHA256.HashData(crosswalkBytes)));
        using var crosswalk = JsonDocument.Parse(crosswalkBytes);
        var root = crosswalk.RootElement;
        var flagged = root.GetProperty("changedBodies").EnumerateArray()
            .SelectMany(row => row.GetProperty("seventhOnlyAlternatives").EnumerateArray())
            .Concat(root.GetProperty("seventhOnlyNames").EnumerateArray()
                .SelectMany(row => row[2].EnumerateArray()))
            .Select(id => id.GetString()!)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(146, flagged.Length);
        Assert.Equal(flagged, Witnesses.Cases.SelectMany(witness => witness.Alternatives).Order(StringComparer.Ordinal));
        Assert.All(Witnesses.Cases, witness =>
        {
            Assert.NotEmpty(witness.Alternatives);
            Assert.NotEmpty(witness.Kinds);
        });
    }

    public static IEnumerable<object[]> Cases() => Witnesses.Cases.Select(witness => new object[] { witness });

    [Theory]
    [MemberData(nameof(Cases), DisableDiscoveryEnumeration = true)]
    public void Paired_examples_exercise_the_flagged_syntax(Witness witness)
    {
        using var positive = Parse(witness.Positive);
        Assert.True(positive.Accepted, witness.Name + " | " + string.Join(" | ", positive.Issues));
        var tree = positive.Tree;
        var kinds = Enumerable.Range(0, tree.NodeCount)
            .Select(index => tree.Language!.GetKindName(tree.Kind(index)))
            .ToHashSet(StringComparer.Ordinal);
        Assert.All(witness.Kinds, kind => Assert.Contains(kind, kinds));

        using var negative = Parse(witness.Negative);
        Assert.False(negative.Accepted, witness.Name + " | " + witness.Negative);
        Assert.Contains(negative.Issues, issue => issue.Severity == DiagnosticSeverity.Error);
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, Witnesses.Profile, "annex-delta.cs", []));
}
