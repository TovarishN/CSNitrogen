using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10StructInitializerTests
{
    [Theory]
    [InlineData("struct S { public S() {} }")]
    [InlineData("readonly struct S { readonly int x = 1; public S() {} }")]
    [InlineData("ref struct S { int x = 1; public S() {} }")]
    [InlineData("struct S<T> { int x = 1; public S(int _) {} }")]
    [InlineData("struct S { int P { get; set; } = 1; public S() {} }")]
    [InlineData("struct S { public event System.Action E = delegate {}; public S() {} }")]
    [InlineData("struct S { int x = 1; public S(int _) : this() {} }")]
    [InlineData("partial struct S { int x = 1; } partial struct S { public S(int _) {} }")]
    public void Parameterless_constructors_and_instance_initializers_start_in_csharp10(string source)
    {
        using var prior = Parse(source, "CSharp9");
        Assert.False(prior.Accepted);
        Assert.Contains(prior.Issues, issue => issue.Category == IssueCategory.UnavailableFeature);
        using var current = Parse(source, "CSharp10");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("struct S { private S() {} }")]
    [InlineData("struct S { internal S() {} }")]
    [InlineData("struct S { S() {} }")]
    [InlineData("struct S { public S() : this() {} }")]
    [InlineData("struct S { public S(int _) : base() {} }")]
    [InlineData("struct S { int x = 1; }")]
    [InlineData("struct S { int P { get; set; } = 1; }")]
    [InlineData("struct S { public event System.Action E = delegate {}; }")]
    [InlineData("struct S { int x = 1; static S() {} }")]
    [InlineData("struct S { int x = 1; class C { public C() {} } }")]
    [InlineData("record struct R { int x = 1; }")]
    [InlineData("record struct R { int P { get; set; } = 1; }")]
    public void Source_local_struct_constructor_restrictions_are_checked(string source)
    {
        using var current = Parse(source, "CSharp10");
        Assert.False(current.Accepted);
        Assert.Contains(current.Issues, issue => issue.Category == IssueCategory.Syntax);
    }

    [Theory]
    [InlineData("CSharp10")]
    [InlineData("CSharp14")]
    public void The_existing_typed_nodes_preserve_constructor_and_initializer_shapes(string profile)
    {
        const string source = "struct S { int Field = 1; public int Property { get; set; } = 2; public S() {} }";
        using var parsed = Parse(source, profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int ctor = Assert.Single(nodes, n => ConstructorDeclarationNode.Is(tree, n));
        int field = Assert.Single(nodes, n => VariableDeclaratorNode.Is(tree, n));
        int property = Assert.Single(nodes, n => PropertyDeclarationNode.Is(tree, n));
        Assert.Equal("()", tree.GetText(ConstructorDeclarationNode.Create(tree, ctor).Parameters.Index).ToString());
        Assert.True(VariableDeclaratorNode.Create(tree, field).Initializer.HasValue);
        Assert.True(PropertyDeclarationNode.Create(tree, property).Initializer.HasValue);
        var language = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve(profile).Profile);
        Assert.Contains("csharp10.struct-constructors-and-initializers", language.Features);
        Assert.DoesNotContain("csharp-10.0.parameterless-struct-constructors", language.MissingFeatures);
    }

    [Theory]
    [InlineData("record struct R() { int x = 1; }")]
    [InlineData("record struct R(int x) { int y = x; }")]
    [InlineData("partial record struct R { int x=1; } partial record struct R { public R() {} }")]
    [InlineData("partial struct S { int x=1; }")]
    [InlineData("struct S { static int x=1; static int P { get; }=2; static S() {} }")]
    [InlineData("struct S { class C { int x=1; public C() {} } }")]
    public void Constructor_evidence_respects_type_boundaries(string source)
    {
        using var parsed = Parse(source, "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "struct-initializers.cs", []));
}
