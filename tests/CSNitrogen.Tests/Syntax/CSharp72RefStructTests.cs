using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp72RefStructTests
{
    [Theory]
    [InlineData("ref struct R {}")]
    [InlineData("readonly struct R { readonly int n; }")]
    [InlineData("public readonly ref partial struct R<T> where T : struct {}")]
    [InlineData("namespace N { class C { [A] private ref /* comment */ struct R { int n; } } }")]
    public void Ref_and_readonly_struct_declarations_start_in_csharp72(string source)
    {
        using var prior = Parse(source, "CSharp7_1");
        using var current = Parse(source, "CSharp7_2");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("ref readonly struct R {}")]
    [InlineData("partial ref struct R {}")]
    [InlineData("ref ref struct R {}")]
    [InlineData("ref class R {}")]
    public void Ref_is_scoped_to_the_struct_declaration_prefix(string source)
    {
        using var parsed = Parse(source, "CSharp7_2");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void Ref_struct_interface_lists_start_in_csharp13()
    {
        const string source = "interface I {} ref struct R : I {} struct S : I {}";
        using var prior = Parse(source, "CSharp12");
        using var current = Parse(source, "CSharp13");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Fact]
    public void A_ref_return_does_not_consume_a_struct_modifier()
    {
        const string source = "ref struct R { ref int M(ref int n) => ref n; }";
        using var parsed = Parse(source, "CSharp7_2");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int declaration = Assert.Single(nodes, n => StructDeclarationNode.Is(tree, n));
        int method = Assert.Single(nodes, n => MethodDeclarationNode.Is(tree, n));
        var modifiers = StructDeclarationNode.Create(tree, declaration).Modifiers;
        Assert.Equal(1, modifiers.Count);
        Assert.True(RefStructModifierModifier.Is(tree, modifiers[0].Index));
        var modifier = RefStructModifierModifier.Create(tree, modifiers[0].Index);
        Assert.Equal("ref", tree.GetText(modifier.Keyword.Index).ToString());
        Assert.True(MethodDeclarationNode.Create(tree, method).Ref.HasValue);
    }

    [Fact]
    public void The_struct_modifier_module_is_independently_selectable()
    {
        const string source = "public readonly ref partial struct R<T> where T : struct {}";
        var baseline = CSharp7_1Composition.CreateBuilder().Build();
        var extended = CSharp7_1Composition.CreateBuilder().Add(RefStructDeclarationsModule.Instance).Build();
        using var prior = baseline.Parse(source, CSharp7_1Composition.Start);
        using var current = extended.Parse(source, CSharp7_1Composition.Start);
        Assert.False(prior.Success);
        Assert.True(current.Success && !current.HasErrors);
    }

    [Fact]
    public void A_readonly_field_remains_available_before_readonly_structs()
    {
        using var parsed = Parse("struct R { readonly int n; }", "CSharp7_1");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Theory]
    [InlineData("CSharp7_2", "csharp-7.2.span-and-ref-like-types")]
    [InlineData("CSharp7_3", "csharp-7.3.expression-variables-in-initializers-and-queries")]
    [InlineData("CSharp13", "csharp-13.0.ref-struct-interfaces")]
    public void Named_profiles_report_their_supported_syntax(string profileName, string inventoryId)
    {
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve(profileName).Profile);
        Assert.Contains(inventoryId, profile.RequestedFeatures);
        Assert.DoesNotContain(inventoryId, profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "ref-struct.cs", []));
}
