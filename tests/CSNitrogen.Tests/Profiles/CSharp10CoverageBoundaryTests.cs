using CSNitrogen.Profiles;

namespace CSNitrogen.Tests.Profiles;

public class CSharp10CoverageBoundaryTests
{
    [Fact]
    public void CSharp10_has_no_unimplemented_release_specific_syntax_entries()
    {
        var release = new Version(10, 0);
        var inventory = FeatureCatalog.Inventory.Where(f => f.Introduced == release).ToArray();
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp10").Profile);

        var syntax = inventory.Where(f => f.Classification == "syntax-or-policy").ToArray();
        Assert.NotEmpty(syntax);
        Assert.All(syntax, f =>
        {
            Assert.True(f.Status is "implemented" or "verified", f.Id);
            Assert.Contains(f.Id, profile.RequestedFeatures);
            Assert.DoesNotContain(f.Id, profile.MissingFeatures);
        });
        Assert.All(inventory.Where(f => f.Classification == "semantic-or-tooling"), f =>
        {
            Assert.True(f.Reviewed);
            Assert.Equal("unimplemented", f.Status);
            Assert.DoesNotContain(f.Id, profile.RequestedFeatures);
        });
        foreach (string id in new[] { "constant-interpolated-strings", "interpolated-string-handlers", "with-expression" })
        {
            var feature = Assert.Single(inventory, f => f.Id == $"csharp-10.0.{id}");
            Assert.Equal("semantic-or-tooling", feature.Classification);
        }
        Assert.False(profile.Complete);
    }
}
