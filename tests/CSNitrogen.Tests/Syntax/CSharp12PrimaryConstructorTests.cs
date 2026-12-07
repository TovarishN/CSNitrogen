using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp12PrimaryConstructorTests
{
    [Theory]
    [InlineData("class C(int x) { int X => x; }")]
    [InlineData("readonly struct S(int x) { public int X => x; }")]
    [InlineData("class C() {} struct S() {}")]
    [InlineData("class B(int x); interface I; class C(int x) : B(x), I;")]
    [InlineData("class B<T>(T x); class C<T>(T x) : B<T>(x) where T : class;")]
    [InlineData("class B; class C(int x) : B;")]
    [InlineData("class Outer { class C(int x); struct S(int x); }")]
    [InlineData("file class C(int x);")]
    [InlineData("partial class C(int x); partial class C { int X => x; }")]
    [InlineData("class C(int x) { C() : this(0) {} }")]
    [InlineData("struct S(int x) { public S() : this(0) {} }")]
    [InlineData("interface I; struct S(int x) : I;")]
    [InlineData("class C; struct S; interface I; enum E;")]
    [InlineData("using Int = System.Int32; enum E : Int;")]
    public void Constructors_and_semicolon_bodies_start_in_csharp12(string source)
    {
        using var prior = Parse(source, "CSharp11");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp12", "CSharp13", "CSharp14" })
        {
            using var current = Parse(source, profile);
            Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        }
    }

    [Theory]
    [InlineData("static class C(int x);")]
    [InlineData("class C(int x) { C() {} }")]
    [InlineData("class C(int x) { C() : base() {} }")]
    [InlineData("struct S(int x) { public S() {} }")]
    [InlineData("class B(int x); class C : B(0);")]
    [InlineData("class B(int x); interface I; class C(int x) : I, B(x);")]
    [InlineData("class B(int x); interface I; class C(int x) : B(x) : I;")]
    [InlineData("interface I; struct S(int x) : I(x);")]
    [InlineData("interface I(int x);")]
    [InlineData("class C { int x; ;")]
    [InlineData("namespace N { class C;; }")]
    public void Invalid_forms_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp12");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Theory]
    [InlineData("CSharp1")]
    [InlineData("CSharp6")]
    [InlineData("CSharp11")]
    [InlineData("CSharp12")]
    public void Ordinary_declarations_keep_their_named_fields(string profile)
    {
        using var parsed = Parse("class B {} class C : B { int field; } struct S { int field; } interface I { int M(); } enum E { A }", profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var declaration = parsed.Classes[1];
        Assert.Equal("C", tree.GetText(declaration.Name.Index).ToString());
        Assert.True(declaration.Bases.HasValue);
        Assert.False(declaration.PrimaryConstructor.HasValue);
        Assert.Equal(1, declaration.Members.Count);

        int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => StructDeclarationNode.Is(tree, node));
        var structure = StructDeclarationNode.Create(tree, index);
        Assert.False(structure.PrimaryConstructor.HasValue);
        Assert.Equal(1, structure.Members.Count);
    }

    [Fact]
    public void The_module_composes_over_csharp11()
    {
        const string source = "class B(int x); class C(int x) : B(x);";
        var builder = CSharp11Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp11Composition.Start);
        using var current = builder.Add(PrimaryConstructorsModule.Instance).Build().Parse(source, CSharp11Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        Assert.Single(Enumerable.Range(0, current.Tree.NodeCount), node => PrimaryBaseCallNode.Is(current.Tree, node));
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp12").Profile);
        Assert.Contains("csharp12.primary-constructors", profile.Features);
        Assert.DoesNotContain("csharp-12.0.primary-constructors", profile.MissingFeatures);
    }

    [Fact]
    public void Incremental_constructor_and_body_edit_matches_fresh_parsing()
    {
        const string before = "class B {} class C { int field; } class D { int field; }";
        const string after = "class B {} class C(int value); class D { int field; }";
        var request = new ParseRequest(after, "CSharp12", "primary-constructors.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        Assert.True(original.Accepted);
        Assert.True(changed.Accepted);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.False(original.Classes[1].PrimaryConstructor.HasValue);
        Assert.True(changed.Classes[1].PrimaryConstructor.HasValue);
        Assert.Equal(0, changed.Classes[1].Members.Count);
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "primary-constructors.cs", []));
}
