using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp13PartialPropertyTests
{
    [Theory]
    [InlineData("partial class C { public partial int P { get; set; } public partial int P { get => 1; set {} } }")]
    [InlineData("partial class C { public partial int this[int x] { get; init; } public partial int this[int x] { get => x; init {} } }")]
    [InlineData("partial class C { public partial int this[int x] { get; } public partial int this[int x] => x; }")]
    [InlineData("partial class C { int n; public partial ref int P { get; } public partial ref int P => ref n; }")]
    [InlineData("partial class C { public partial int P { get; } public extern partial int P { get; } }")]
    [InlineData("partial struct C { public readonly partial int P { get; set; } public readonly partial int P { get => 1; set {} } }")]
    [InlineData("partial record C { public partial int P { get; } public partial int P => 0; }")]
    [InlineData("partial interface I { private partial int P { get; } private partial int P => 1; }")]
    [InlineData("partial interface I { public partial int P { get; private set; } public partial int P { get => 1; private set {} } }")]
    [InlineData("interface J { int P { get; } } partial interface I : J { new partial int P { get; } new partial int P => 1; }")]
    public void Partial_members_start_in_csharp13(string source)
    {
        using var prior = Parse(source, "CSharp12");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp13", "CSharp14" })
        {
            using var current = Parse(source, profile);
            AssertAccepted(current);
            Assert.Equal(2, PartialModifiers(current.Tree).Count());
        }
    }

    [Theory]
    [InlineData("class C { partial int P { get; } }")]
    [InlineData("partial class C { class D { partial int P { get; } } }")]
    [InlineData("abstract partial class C { public abstract partial int P { get; } }")]
    [InlineData("interface I { int P { get; } } partial class C : I { partial int I.P => 1; }")]
    [InlineData("interface I { int this[int i] { get; } } partial class C : I { partial int I.this[int i] => 1; }")]
    [InlineData("partial class C { public partial int P { get; } = 1; }")]
    [InlineData("partial class C { public partial int P { get => 1; set; } }")]
    [InlineData("partial class C { public partial int this[int i] { get => i; set; } }")]
    [InlineData("partial class C { public extern partial int P => 1; }")]
    [InlineData("partial class C { public static partial int this[int i] => i; }")]
    [InlineData("partial class C { partial public int P { get; } }")]
    [InlineData("partial class C { public partial partial int P { get; } }")]
    [InlineData("partial class C { partial int value; }")]
    public void Invalid_single_declarations_are_rejected(string source)
    {
        using var candidate = Parse(source, "CSharp13");
        Assert.False(candidate.Accepted);
        Assert.NotEmpty(candidate.Issues);
    }

    [Theory]
    [InlineData("partial class C { public partial int P { get; set; } public partial int P { get => 1; set; } }")]
    [InlineData("partial class C { public partial int P { get; set; } public partial int P { get => field; set; } = 1; }")]
    public void Csharp14_can_supply_backing_storage_for_implemented_properties(string source)
    {
        using var earlier = Parse(source, "CSharp13");
        Assert.False(earlier.Accepted);
        using var current = Parse(source, "CSharp14");
        AssertAccepted(current);
    }

    [Fact]
    public void Existing_members_keep_their_typed_views()
    {
        const string source = """
            class partial {}
            partial class C
            {
                public partial P { get; }
                public int partial => 1;
                partial void M();
            }
            """;
        using var candidate = Parse(source, "CSharp13");
        AssertAccepted(candidate);
        var tree = candidate.Tree;
        Assert.Empty(PartialModifiers(tree));
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Single(nodes, node => PropertyDeclarationNode.Is(tree, node));
        Assert.Single(nodes, node => ExpressionBodiedPropertyMemberDeclarationExtension.Is(tree, node));
        Assert.Single(nodes, node => MethodDeclarationNode.Is(tree, node));
    }

    [Fact]
    public void Partial_modifier_composes_over_csharp12()
    {
        const string source = "partial class C { public partial int P { get; } }";
        var builder = CSharp12Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp12Composition.Start);
        using var current = builder.Add(PartialPropertiesModule.Instance).Build().Parse(source, CSharp12Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        Assert.Single(PartialModifiers(current.Tree));

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp13").Profile);
        Assert.Contains("csharp13.partial-properties", profile.Features);
        Assert.DoesNotContain("csharp-13.0.partial-properties", profile.MissingFeatures);
    }

    [Fact]
    public void Adding_partial_incrementally_matches_a_fresh_parse()
    {
        const string before = "partial class C { public int P { get; } void M() {} }";
        const string after = "partial class C { public partial int P { get; } void M() {} }";
        var request = new ParseRequest(after, "CSharp13", "partial-properties.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);
        Assert.Single(PartialModifiers(changed.Tree));
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "partial-properties.cs", []));

    private static IEnumerable<int> PartialModifiers(SyntaxTree tree) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => PartialPropertyModifierModifier.Is(tree, node));

    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
