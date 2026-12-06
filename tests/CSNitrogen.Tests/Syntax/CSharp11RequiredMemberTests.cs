using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11RequiredMemberTests
{
    [Theory]
    [InlineData("public class C { public required int A, B; }")]
    [InlineData("public struct S { required public int P { get; set; } }")]
    [InlineData("public record R { public required string Name { get; init; } }")]
    [InlineData("public record struct R { public required int Name { get; init; } }")]
    [InlineData("public ref struct S { public required int F; }")]
    [InlineData("public struct S { public required readonly int P { get => 1; set {} } }")]
    [InlineData("public abstract class C { public abstract required int P { get; init; } }")]
    [InlineData("public class C { public required volatile int F; }")]
    [InlineData("class C { public required int F = 1; }")]
    [InlineData("class @required {} class C { public required @required required; }")]
    [InlineData("class C { public required global::System.Int32 P { get; init; } }")]
    [InlineData("class C { public required (int a, int b) P; }")]
    [InlineData("class C { public required int? P; }")]
    [InlineData("class C { public required int P { init {} } }")]
    [InlineData("public readonly struct S { public required int P { get; init; } }")]
    [InlineData("public readonly struct S { public required int P { get => 1; set {} } }")]
    public void Required_properties_and_fields_start_at_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { public required required int F; }")]
    [InlineData("class C { public static required int F; }")]
    [InlineData("class C { public static required int P { get; set; } }")]
    [InlineData("class C { public required readonly int F; }")]
    [InlineData("unsafe struct S { public required fixed int F[2]; }")]
    [InlineData("class C { public required const int F = 1; }")]
    [InlineData("class C { public required int P { get; } }")]
    [InlineData("class C { public required int P => 1; }")]
    [InlineData("class C { public required int this[int i] { get => 1; set {} } }")]
    [InlineData("class C { public required void M() {} }")]
    [InlineData("interface I { required int P { get; set; } }")]
    [InlineData("interface I { required M(); }")]
    [InlineData("class C { public required event System.Action E; }")]
    [InlineData("interface I { int P { get; set; } } class C : I { required int I.P { get; set; } }")]
    [InlineData("class C { public required ref int P => throw null; }")]
    [InlineData("class C { public required C() {} }")]
    [InlineData("required record R {}")]
    [InlineData("class C { public requ\\u0069red int F; }")]
    [InlineData("class C { public @required int F; }")]
    [InlineData("static class C { public required int F; }")]
    [InlineData("static class C { public required int P { get; set; } }")]
    [InlineData("readonly struct S { public required int F; }")]
    [InlineData("readonly record struct R { public required int F; }")]
    [InlineData("readonly struct S { public required int P { get; set; } }")]
    [InlineData("class C { public required virtual int F; }")]
    [InlineData("class C { public required extern int F; }")]
    public void Invalid_required_declarations_are_rejected(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.False(document.Accepted);
    }

    [Theory]
    [InlineData("class required {}")]
    [InlineData("class C<required> {}")]
    [InlineData("class C { void M<required>() {} }")]
    [InlineData("class @required {} class C { public required P; }")]
    [InlineData("namespace required { class T {} } class C { required.T M; }")]
    [InlineData("using required = System.Int32; class C {}")]
    [InlineData("global using /*keep*/ required = System.Int32; class C {}")]
    public void Unescaped_required_cannot_name_a_type_or_alias_or_start_a_member_type_in_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        using var current = Parse(source, "CSharp11");
        Assert.False(current.Accepted);
    }

    [Theory]
    [InlineData("class @required { public @required() {} } class C { public @required required; }")]
    [InlineData("class C { int required; int M(int required) => required; }")]
    [InlineData("namespace required { class T {} } class C { global::required.T M; }")]
    [InlineData("class @required {} class C { void M(required p) { required value = p; } }")]
    [InlineData("using @required = System.Int32; class C { @required F; }")]
    [InlineData("global using requ\\u0069red = System.Int32; class C { requ\\u0069red F; }")]
    [InlineData("class requ\\u0069red {} class C<requ\\u0069red> {}")]
    [InlineData("extern alias required; class C {}")]
    public void Required_retains_identifier_meaning_outside_its_keyword_positions(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
    }

    [Fact]
    public void Existing_member_nodes_keep_their_shape_with_the_required_modifier()
    {
        const string source = "public class C { public required int A, B; required /* keep */ public int P { get; init; } }";
        using var document = Parse(source, "CSharp14");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int field = Assert.Single(nodes, n => FieldDeclarationNode.Is(tree, n));
        int property = Assert.Single(nodes, n => PropertyDeclarationNode.Is(tree, n));
        Assert.Equal(2, FieldDeclarationNode.Create(tree, field).Value.Variables.Count);
        Assert.Equal(2, PropertyDeclarationNode.Create(tree, property).Accessors.Count);
        foreach (int body in new[] { field, property })
        {
            var member = MemberDeclarationNode.Create(tree, tree.Parent(body));
            var modifier = Assert.Single(Enumerable.Range(0, member.Modifiers.Count).Select(i => member.Modifiers[i]),
                m => RequiredModifierModifier.Is(tree, m.Index));
            var required = RequiredModifierModifier.Create(tree, modifier.Index);
            Assert.Equal("required", tree.GetText(required.Keyword.Index).ToString());
        }

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.Contains("csharp11.required-members", profile.Features);
        Assert.DoesNotContain("csharp-11.0.required-members", profile.MissingFeatures);
    }

    [Fact]
    public void The_required_modifier_module_can_be_composed_independently()
    {
        const string source = "public class C { public required int F; }";
        var builder = CSharp10Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        using var current = builder.Add(RequiredMembersModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(current.Success && !current.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "required-members.cs", []));
}
