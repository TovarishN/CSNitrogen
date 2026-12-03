using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8ReadonlyMemberTests
{
    [Theory]
    [InlineData("struct S { readonly int M() => 0; }")]
    [InlineData("readonly struct S { readonly void M<T>(T value) where T : struct {} }")]
    [InlineData("struct S { public readonly override string ToString() => \"\"; }")]
    [InlineData("struct S { readonly int P { get; } }")]
    [InlineData("struct S { readonly int P { get => 0; set {} } }")]
    [InlineData("struct S { int P { readonly get; set; } }")]
    [InlineData("struct S { extern readonly int P { get; set; } }")]
    [InlineData("struct S { extern int P { get; readonly set; } }")]
    [InlineData("struct S { public int P { get => 0; private readonly set {} } }")]
    [InlineData("struct S { public int P { get => 0; readonly /* comment */ private set {} } }")]
    [InlineData("struct S { readonly int this[int i] { get => i; set {} } }")]
    [InlineData("struct S { int this[int i] { readonly get => i; set {} } }")]
    [InlineData("struct S { readonly event System.Action E { add {} remove {} } }")]
    [InlineData("struct S { readonly event System.Action E { add => N(); remove => N(); } static void N() {} }")]
    [InlineData("interface I { int P {get;set;} } struct S : I { int I.P { readonly get => 0; set {} } }")]
    public void Readonly_members_start_in_csharp8(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp8");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        using var latest = Parse(source, "CSharp14");
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("struct S { static readonly int M() => 0; }")]
    [InlineData("struct S { readonly readonly int M() => 0; }")]
    [InlineData("class C { readonly int M() => 0; }")]
    [InlineData("struct S { class C { readonly int M() => 0; } }")]
    [InlineData("struct S { protected readonly int M() => 0; }")]
    [InlineData("struct S { public int P { get => 0; readonly protected set {} } }")]
    [InlineData("struct S { readonly class C {} }")]
    [InlineData("struct S { readonly interface I {} }")]
    [InlineData("struct S { readonly enum E { A } }")]
    [InlineData("struct S { readonly delegate int M(); }")]
    [InlineData("unsafe struct S { readonly fixed int mat[5]; }")]
    [InlineData("struct S { readonly S(int x) {} }")]
    [InlineData("struct S { readonly event System.Action E; }")]
    [InlineData("struct S { event System.Action E { readonly add {} remove {} } }")]
    [InlineData("struct S { int P { readonly get => 0; } }")]
    [InlineData("struct S { int this[int i] { readonly get => i; } }")]
    [InlineData("struct S { int P { readonly get => 0; readonly set {} } }")]
    [InlineData("struct S { readonly int P { readonly get => 0; set {} } }")]
    [InlineData("struct S { int P { get; readonly set; } }")]
    [InlineData("struct S { readonly int P { get; set; } }")]
    [InlineData("struct S { static int P { readonly get => 0; set {} } }")]
    [InlineData("class C { int P { readonly get => 0; set {} } }")]
    [InlineData("struct S { public int P { readonly readonly get => 0; set {} } }")]
    public void Readonly_member_and_accessor_restrictions_are_source_local(string source)
    {
        using var parsed = Parse(source, "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("class C { static readonly int F = 0; }", "CSharp1")]
    [InlineData("readonly struct S { readonly int F; }", "CSharp7_2")]
    [InlineData("class C { static int f; ref readonly int M() => ref f; }", "CSharp7_2")]
    [InlineData("struct S { public int P { get => 0; private set {} } }", "CSharp7_3")]
    public void Existing_readonly_and_accessor_syntax_is_retained(string source, string profile)
    {
        using var parsed = Parse(source, profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void Accessor_views_keep_readonly_and_accessibility_spans_in_both_orders()
    {
        const string source = "struct S { public int P { get => 0; readonly /* gap */ private set {} } " +
            "public int Q { get => 0; private readonly set {} } }";
        using var parsed = Parse(source, "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int before = Assert.Single(nodes, node => ReadonlyAccessorModifierAccessorModifiers.Is(tree, node));
        int after = Assert.Single(nodes, node => AccessibilityBeforeReadonlyAccessorModifierAccessorModifiers.Is(tree, node));
        var leading = ReadonlyAccessorModifierAccessorModifiers.Create(tree, before);
        var trailing = AccessibilityBeforeReadonlyAccessorModifierAccessorModifiers.Create(tree, after);
        Assert.Equal("readonly", tree.GetText(leading.Keyword.Index).ToString());
        Assert.Equal("readonly", tree.GetText(trailing.Keyword.Index).ToString());
        Assert.Equal("private", tree.GetText(leading.Accessibility.Value.Index).ToString());
        Assert.Equal("private", tree.GetText(trailing.Accessibility.Index).ToString());
        Assert.True(leading.Keyword.Span.Start < leading.Accessibility.Value.Span.Start);
        Assert.True(trailing.Keyword.Span.Start > trailing.Accessibility.Span.Start);
    }

    [Fact]
    public void The_accessor_modifier_module_composes_with_the_baseline()
    {
        const string source = "struct S { int P { readonly get { return 0; } set {} } }";
        var baseline = CSharp1SafeComposition.CreateBuilder().Build();
        var extended = CSharp1SafeComposition.CreateBuilder().Add(ReadonlyAccessorModifiersModule.Instance).Build();
        using var without = baseline.Parse(source, CSharp1SafeComposition.Start);
        using var with = extended.Parse(source, CSharp1SafeComposition.Start);
        Assert.True(!without.Success || without.HasErrors);
        Assert.True(with.Success && !with.HasErrors);
    }

    [Fact]
    public void The_source_policy_checks_the_version_of_a_composed_accessor_tree()
    {
        const string source = "struct S { int P { readonly get => 0; set {} } }";
        using var parsed = Parse(source, "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var issues = CSharpSyntaxPolicy.Check(parsed.Tree, new Version(7, 3));
        var issue = Assert.Single(issues, item => item.Code == "CSN2011");
        Assert.Equal("readonly", source.Substring(issue.Span.Start, issue.Span.Length));
    }

    [Fact]
    public void The_named_profile_reports_readonly_member_support()
    {
        const string feature = "csharp-8.0.readonly-members";
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp8").Profile);
        Assert.Contains(feature, profile.RequestedFeatures);
        Assert.DoesNotContain(feature, profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "readonly-members.cs", []));
}
