using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9InitAccessorTests
{
    [Theory]
    [InlineData("class C { public int P { get; init; } }")]
    [InlineData("class C { public int P { init; get; } }")]
    [InlineData("class C { public int P { get; private init; } = 1; }")]
    [InlineData("class C { int x; int P { get => x; init => x = value; } }")]
    [InlineData("class C { int x; int P { init { x = value; } } }")]
    [InlineData("class C { int x; int this[int i] { get => x; init { x = value; } } }")]
    [InlineData("interface I { int P { get; init; } int this[int i] { get; init; } }")]
    [InlineData("interface I { int P { get => 1; init {} } }")]
    [InlineData("interface I { int P { get; init; } } class C : I { int I.P { get => 1; init {} } }")]
    [InlineData("readonly struct S { public int P { get; init; } }")]
    [InlineData("struct S { public readonly int P { get; init; } }")]
    [InlineData("abstract class C { public abstract int P { init; } }")]
    [InlineData("interface I { int P { init; } }")]
    [InlineData("abstract class C { public abstract int this[int i] { init; } }")]
    [InlineData("class C { public extern int this[int i] { init; } }")]
    public void Init_accessors_start_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        using var latest = Parse(source, "CSharp14");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("class C { int P { get; set; init; } }")]
    [InlineData("class C { int P { get; init; set; } }")]
    [InlineData("class C { int P { get; init; init; } }")]
    [InlineData("class C { static int P { get; init; } }")]
    [InlineData("interface I { static int P { get; init; } }")]
    [InlineData("interface I { int P { get; set; init; } }")]
    [InlineData("struct S { int P { get => 1; readonly init {} } }")]
    [InlineData("class C { int f; ref int P { get => ref f; init {} } }")]
    [InlineData("class C { int P { init; } }")]
    [InlineData("class C { event System.Action E { add {} init {} } }")]
    [InlineData("class C { int P { get; @init; } }")]
    [InlineData("class C { int P { get; \\u0069nit; } }")]
    [InlineData("class C { int P { get; initial; } }")]
    [InlineData("class C { int this[int i] { get; init; } }")]
    [InlineData("class C { int this[int i] { get; init {} } }")]
    [InlineData("interface I { int this[int i] { get => 0; init; } }")]
    [InlineData("interface I { int P { get; init {} } }")]
    public void Init_accessor_restrictions_are_source_local(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Theory]
    [InlineData("class C { int P { get; init {} } }")]
    [InlineData("class C { int P { get => 0; init; } }")]
    public void Mixing_an_init_body_with_a_bodyless_accessor_starts_in_csharp14(string source)
    {
        using var prior = Parse(source, "CSharp13");
        using var current = Parse(source, "CSharp14");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Fact]
    public void Init_remains_an_ordinary_identifier_outside_accessors()
    {
        const string source = "class init { int @init; void M(int init) { this.@init = init; } }";
        foreach (var profile in new[] { "CSharp8", "CSharp9" })
        {
            using var parsed = Parse(source, profile);
            Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        }
    }

    [Fact]
    public void Property_accessors_preserve_the_typed_keyword_and_body()
    {
        const string source = "class C { int field; int P { get => field; init => field = value; } }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var accessor = Assert.Single(Enumerable.Range(0, tree.NodeCount)
            .Where(n => AccessorNode.Is(tree, n)).Select(n => AccessorNode.Create(tree, n)),
            a => InitAccessorKeywordAdditionalAccessorKeyword.Is(tree, a.Keyword.Index));
        var keyword = InitAccessorKeywordAdditionalAccessorKeyword.Create(tree, accessor.Keyword.Index).Keyword;
        Assert.Equal("init", tree.GetText(keyword.Index).ToString());
        Assert.Equal("=> field = value;", tree.GetText(accessor.Body.Index).ToString());
    }

    [Fact]
    public void Init_accessor_module_composes_over_baseline_declarations()
    {
        const string source = "class C { int P { get { return 1; } init {} } }";
        var builder = CSharp1Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp1Composition.Start);
        using var current = builder.Add(InitAccessorsModule.Instance).Build().Parse(source, CSharp1Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.init-accessors", profile.Features);
        Assert.DoesNotContain("csharp-9.0.init-only-setters", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "init-accessors.cs", []));
}
