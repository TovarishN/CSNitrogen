using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8UsingDeclarationTests
{
    [Theory]
    [InlineData("void M() { using var r = Open(); }")]
    [InlineData("void M() { using Resource a = Open(), b = Open(); }")]
    [InlineData("void M() { label: using var r = Open(); }")]
    [InlineData("void M(int n) { switch(n) { case 0: { using var r = Open(); break; } } }")]
    [InlineData("void M(int n) { switch(n) { case 0: label: using var r = Open(); break; } }")]
    [InlineData("async Task M() { await using var r = Open(); }")]
    [InlineData("async Task M() { if (ready) await using (Open()) Use(); }")]
    [InlineData("async Task M() { await using (Resource a = Open(), b = Open()) {} }")]
    [InlineData("async Task M() { async Task Local() { await using var r = Open(); } }")]
    public void Using_declarations_and_awaited_using_begin_in_csharp8(string member)
    {
        string source = "class C { " + member + " }";
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("void M() { using Resource r; }")]
    [InlineData("void M() { using Resource a = Open(), b; }")]
    [InlineData("void M() { if (ready) using var r = Open(); }")]
    [InlineData("void M() { using ref Resource r = ref Open(); }")]
    [InlineData("void M() { await using var r = Open(); }")]
    [InlineData("async Task M() { void Local(){ await using var r = Open(); } }")]
    [InlineData("async Task M() { await using (Resource r) {} }")]
    public void Resource_initializers_and_using_placement_are_required(string member)
    {
        using var result = Parse("class C { " + member + " }", "CSharp8");
        Assert.False(result.Accepted);
    }

    [Theory]
    [InlineData("using var r = Open();")]
    [InlineData("await using var r = Open();")]
    public void Using_declarations_in_switch_sections_require_an_explicit_block(string statement)
    {
        using var parsed = Parse("class C { async Task M(int n) { switch(n) { case 0: " + statement + " break; } } }", "CSharp8");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2010");
    }

    [Theory]
    [InlineData("lock (gate) { await using var r = Open(); }")]
    [InlineData("unsafe { await using (Open()) {} }")]
    public void Await_using_obeys_the_existing_await_context_restrictions(string body)
    {
        using var parsed = Parse("class C { async Task M() { " + body + " } }", "CSharp8");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2050");
    }

    [Fact]
    public void Using_declarations_have_ordered_typed_resources_and_keep_the_existing_statement_view()
    {
        const string source = "class C { void M() { using Resource a = Open(), b = OpenOther(); using (a) {} } }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int declaration = Assert.Single(nodes, n => UsingDeclarationNode.Is(tree, n));
        Assert.Single(nodes, n => UsingStatementNode.Is(tree, n));
        var resource = UsingDeclarationNode.Create(tree, declaration).Resource;
        Assert.Equal("Resource", tree.GetText(resource.Type.Index).ToString());
        Assert.Equal(2, resource.Variables.Count);
        Assert.Equal("a", tree.GetText(resource.Variables[0].Name.Index).ToString());
        Assert.Equal("OpenOther()", tree.GetText(resource.Variables[1].Value.Index).ToString());
    }

    [Fact]
    public void Synchronous_using_declarations_compose_without_await_using()
    {
        const string declaration = "class C { void M() { using var r = Open(); } }";
        const string awaited = "class C { async Task M() { await using var r = Open(); } }";
        var baseline = CSharp7_3Composition.CreateBuilder().Build();
        var sync = CSharp7_3Composition.CreateBuilder().Add(UsingDeclarationsModule.Instance).Build();
        var both = CSharp7_3Composition.CreateBuilder().Add(UsingDeclarationsModule.Instance)
            .Add(AwaitUsingModule.Instance).Build();
        using var prior = baseline.Parse(declaration, CSharp7_3Composition.Start);
        using var syncDeclaration = sync.Parse(declaration, CSharp7_3Composition.Start);
        using var syncAwaited = sync.Parse(awaited, CSharp7_3Composition.Start);
        using var awaitedDeclaration = both.Parse(awaited, CSharp7_3Composition.Start);
        Assert.False(prior.Success);
        Assert.True(syncDeclaration.Success && !syncDeclaration.HasErrors);
        Assert.False(syncAwaited.Success);
        Assert.True(awaitedDeclaration.Success && !awaitedDeclaration.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "using-declaration.cs", []));
}
