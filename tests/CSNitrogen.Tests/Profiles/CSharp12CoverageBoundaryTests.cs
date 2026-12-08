using CSNitrogen.Profiles;

namespace CSNitrogen.Tests.Profiles;

public sealed class CSharp12CoverageBoundaryTests
{
    [Fact]
    public void The_tracked_csharp12_syntax_entries_have_parser_coverage()
    {
        var release = new Version(12, 0);
        var inventory = FeatureCatalog.Inventory.Where(feature => feature.Introduced == release).ToArray();
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp12").Profile);
        var syntax = inventory.Where(feature => feature.Classification == "syntax-or-policy").ToArray();
        Assert.NotEmpty(syntax);
        Assert.All(syntax, feature =>
        {
            Assert.True(feature.Status is "implemented" or "verified", feature.Id);
            Assert.Contains(feature.Id, profile.RequestedFeatures);
            Assert.DoesNotContain(feature.Id, profile.MissingFeatures);
        });

        foreach (string name in new[] { "inline-arrays", "nameof-accessing-instance-members" })
        {
            string id = $"csharp-12.0.{name}";
            var feature = Assert.Single(inventory, item => item.Id == id);
            Assert.Equal("semantic-or-tooling", feature.Classification);
            Assert.True(feature.Reviewed);
            Assert.Equal("unimplemented", feature.Status);
            Assert.DoesNotContain(id, profile.RequestedFeatures);
            Assert.DoesNotContain(id, profile.MissingFeatures);
        }
        Assert.False(profile.Complete);
    }
}
