using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Profiles;

public class CSharp11BindingBoundaryTests
{
    [Theory]
    [InlineData("auto-default-structs")]
    [InlineData("extended-nameof-scope-in-attributes")]
    [InlineData("generic-attributes")]
    [InlineData("numeric-intptr")]
    [InlineData("pattern-match-span-char-on-a-constant-string")]
    [InlineData("relaxing-shift-operator-requirements")]
    public void Reviewed_compiler_features_do_not_count_as_missing_parser_syntax(string feature)
    {
        string id = $"csharp-11.0.{feature}";
        var item = Assert.Single(FeatureCatalog.Inventory, f => f.Id == id);
        Assert.Equal("semantic-or-tooling", item.Classification);
        Assert.True(item.Reviewed);
        Assert.Equal("unimplemented", item.Status);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.DoesNotContain(id, profile.RequestedFeatures);
        Assert.DoesNotContain(id, profile.MissingFeatures);
    }

    [Theory]
    [InlineData("CSharp2")]
    [InlineData("CSharp6")]
    [InlineData("CSharp10")]
    [InlineData("CSharp11")]
    public void The_existing_attribute_view_exposes_the_constructed_type_name(string profile)
    {
        const string source = "[A<int>] class C {} class AAttribute<T> : System.Attribute {}";
        using var document = CSharpParser.Parse(new(source, profile, "attribute.cs", []));
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        var tree = document.Tree;
        int attribute = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => AttributeNode.Is(tree, node));
        var view = AttributeNode.Create(tree, attribute);
        Assert.Equal("A", tree.GetText(view.Name.Index).ToString());
        Assert.True(view.Suffix.HasValue);
        Assert.Equal("<int>", tree.GetText(view.Suffix.Value.Index).ToString());
    }
}
