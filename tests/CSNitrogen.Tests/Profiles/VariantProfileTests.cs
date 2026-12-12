using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using Nitrogen;

namespace CSNitrogen.Tests.Profiles;

public class VariantProfileTests
{
    [Theory]
    [InlineData("CSharp1", "CSharp1Safe", "baseline.unsafe-syntax", "Grammars/Unsafe.ngr", "CSharp.Unsafe")]
    [InlineData("CSharp3", "CSharp3NoQueries", "csharp3.queries", "Grammars/Queries.ngr", "CSharp.Queries")]
    public void Variant_omits_only_the_selected_capability_and_its_grammar(
        string baselineName, string variantName, string feature, string grammar, string module)
    {
        var baseline = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve(baselineName).Profile);
        var variant = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve(variantName).Profile);
        Assert.Equal(baseline.Version, variant.Version);
        Assert.Equal(baseline.RequestedFeatures, variant.RequestedFeatures);
        Assert.Equal(baseline.Features.Where(id => id != feature), variant.Features);
        Assert.Equal(baseline.Grammars.Where(path => path != grammar), variant.Grammars);
        Assert.Equal(baseline.Policies, variant.Policies);
        Assert.Equal(FeatureCatalog.CoverageMappings.Where(mapping =>
                baseline.RequestedFeatures.Contains(mapping.InventoryId) && mapping.Capabilities.Contains(feature))
            .Select(mapping => mapping.InventoryId).Order(StringComparer.Ordinal), variant.MissingFeatures);
        Assert.NotEmpty(variant.MissingFeatures);
        Assert.True(baseline.Complete);
        Assert.False(variant.Complete);

        using var baselineDocument = CSharpParser.Parse(new("", baselineName, "baseline.cs", []));
        using var variantDocument = CSharpParser.Parse(new("", variantName, "variant.cs", []));
        var baselineModules = baselineDocument.Tree.Language!.Modules.Select(item => item.Name).ToArray();
        Assert.Contains(module, baselineModules);
        Assert.Equal(baselineModules.Where(name => name != module).Order(StringComparer.Ordinal),
            variantDocument.Tree.Language!.Modules.Select(item => item.Name).Order(StringComparer.Ordinal));
        Assert.True(variantDocument.Accepted);
        Assert.False(variantDocument.ProfileComplete);
    }

    [Theory]
    [InlineData("CSharp1Safe", "CSharp1", "unsafe class C { int* p; }", false)]
    [InlineData("CSharp1Safe", "CSharp1", "class C { unsafe void M() { int* p = stackalloc int[1]; } }", false)]
    [InlineData("CSharp1Safe", "CSharp1", "class C { int M() { return sizeof(int); } }", true)]
    [InlineData("CSharp3NoQueries", "CSharp3", "class C { object M(int[] xs) { return from x in xs select x; } }", false)]
    [InlineData("CSharp3NoQueries", "CSharp3", "class C { object M() { return x => x + 1; } }", true)]
    [InlineData("CSharp3NoQueries", "CSharp3", "class C { int from; int select; }", true)]
    public void Variant_changes_syntax_acceptance_only_for_the_omitted_module(
        string variant, string baseline, string source, bool accepted)
    {
        using var baselineDocument = CSharpParser.Parse(new(source, baseline, "baseline.cs", []));
        using var variantDocument = CSharpParser.Parse(new(source, variant, "variant.cs", []));
        Assert.True(baselineDocument.Accepted, string.Join("\n", baselineDocument.Issues));
        Assert.Equal(accepted, variantDocument.Accepted);
        Assert.Equal(variant, variantDocument.Profile);
    }

    [Theory]
    [InlineData("CSharp1Safe", "CSharp1")]
    [InlineData("CSharp3NoQueries", "CSharp3")]
    public void Variant_can_reparse_after_preprocessing_and_cannot_reuse_another_profiles_tree(string variant, string baseline)
    {
        const string source = "#if OFF\ninvalid text\n#endif\nclass C { int value = 1; }";
        const string edited = "#if OFF\ninvalid text\n#endif\nclass C { int value = 2; }";
        var changes = new[] { TextChange.Between(source, edited) };
        using var previous = CSharpParser.ParseIncremental(new(source, variant, "variant.cs", []));
        using var reparsed = CSharpParser.Reparse(previous, new(edited, variant, "variant.cs", []), changes);
        using var fresh = CSharpParser.Parse(new(edited, variant, "variant.cs", []));
        Assert.True(previous.Accepted);
        Assert.True(reparsed.Accepted);
        Assert.Equal(fresh.MaskedText, reparsed.MaskedText);
        Assert.Equal(fresh.Issues, reparsed.Issues);
        Assert.Equal(edited, reparsed.OriginalText);
        Assert.Throws<ArgumentException>(() =>
            CSharpParser.Reparse(previous, new(edited, baseline, "variant.cs", []), changes));
    }
}
