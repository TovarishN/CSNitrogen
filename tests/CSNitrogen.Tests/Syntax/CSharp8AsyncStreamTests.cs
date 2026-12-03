using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8AsyncStreamTests
{
    [Theory]
    [InlineData("async Task M() { await foreach (var x in Stream()) Use(x); }")]
    [InlineData("async Task M() { if (ready) await foreach (int x in Stream()) { Use(x); } }")]
    [InlineData("async Task M() { await foreach (var (x,y) in Stream()) Use(x,y); }")]
    [InlineData("async Task M() { await foreach ((int x, int y) in Stream()) Use(x,y); }")]
    [InlineData("async Task M() { await foreach ((_,_) in Stream()) {} }")]
    [InlineData("async IAsyncEnumerable<int> M() { await F(); yield return 1; }")]
    [InlineData("async IAsyncEnumerator<int> M() { await F(); yield break; }")]
    [InlineData("void M() { async IAsyncEnumerable<int> Local() { await F(); yield return 1; } }")]
    [InlineData("async IAsyncEnumerable<int> M() { await foreach(var x in Stream()) yield return x; }")]
    public void Async_stream_syntax_starts_in_csharp8(string member)
    {
        string source = "class C { " + member + " }";
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Fact]
    public void A_nested_synchronous_iterator_does_not_make_its_enclosing_async_method_an_iterator()
    {
        const string source = "class C { async Task M() { IEnumerable<int> Local() { yield return 1; } await F(); } }";
        using var prior = Parse(source, "CSharp7_3");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
    }

    [Theory]
    [InlineData("void M() { await foreach (int x in Stream()) {} }")]
    [InlineData("async Task M() { void Local() { await foreach (int x in Stream()) {} } }")]
    [InlineData("async Task M() { await foreach (x in Stream()) {} }")]
    [InlineData("void M() { object f = async () => { yield return 1; }; }")]
    public void Await_foreach_and_yield_require_their_owning_contexts(string member)
    {
        using var parsed = Parse("class C { " + member + " }", "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("lock (gate) { await foreach(var x in Stream()) {} }")]
    [InlineData("unsafe { await foreach(var (x,y) in Stream()) {} }")]
    public void Await_foreach_reuses_await_context_restrictions(string body)
    {
        using var parsed = Parse("class C { async Task M() { " + body + " } }", "CSharp8");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2050");
    }

    [Theory]
    [InlineData("CSharp5")]
    [InlineData("CSharp6")]
    [InlineData("CSharp7_3")]
    public void Each_earlier_async_profile_reports_the_iterator_version_boundary(string profile)
    {
        const string source = "class C { async IAsyncEnumerable<int> M(){ yield return 1; } }";
        using var prior = Parse(source, profile);
        Assert.Contains(prior.Issues, issue =>
            issue.Category == IssueCategory.UnavailableFeature && issue.Message == "Async iterators require C# 8.");
    }

    [Fact]
    public void An_ordinary_awaited_loop_wraps_the_existing_foreach_view()
    {
        const string source = "class C { async Task M(){ await foreach (int x in Stream()) Use(x); } }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => AwaitForeachStatementEmbeddedStatement.Is(tree, n));
        var awaited = AwaitForeachStatementEmbeddedStatement.Create(tree, node);
        Assert.Equal("await", tree.GetText(awaited.Await.Index).ToString());
        Assert.Equal("int", tree.GetText(awaited.Value.Type.Index).ToString());
        Assert.Equal("x", tree.GetText(awaited.Value.Name.Index).ToString());
        Assert.Equal("Stream()", tree.GetText(awaited.Value.Source.Index).ToString());
    }

    [Fact]
    public void Ordinary_await_foreach_composes_independently_of_deconstruction()
    {
        const string ordinary = "class C { async Task M(){ await foreach (var x in Stream()) {} } }";
        const string deconstructing = "class C { async Task M(){ await foreach (var (x,y) in Stream()) {} } }";
        var basis = CSharp6Composition.CreateBuilder().Add(AwaitForeachModule.Instance).Build();
        var both = CSharp7_3Composition.CreateBuilder().Add(AwaitForeachModule.Instance)
            .Add(AwaitForeachDeconstructionModule.Instance).Build();
        using var prior = basis.Parse(deconstructing, CSharp6Composition.Start);
        using var simple = basis.Parse(ordinary, CSharp6Composition.Start);
        using var extended = both.Parse(deconstructing, CSharp7_3Composition.Start);
        Assert.False(prior.Success);
        Assert.True(simple.Success && !simple.HasErrors);
        Assert.True(extended.Success && !extended.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "async-stream.cs", []));
}
