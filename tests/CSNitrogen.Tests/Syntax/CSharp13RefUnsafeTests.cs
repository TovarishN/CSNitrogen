using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp13RefUnsafeTests
{
    private const string Prefix = "using System; using System.Collections.Generic; using System.Threading.Tasks; ";

    [Theory]
    [InlineData("class C { async Task M(){int x=0;ref int y=ref x;y++;await Task.Yield();} }")]
    [InlineData("class C { IEnumerable<int> M(){int x=0;ref int y=ref x;y++;yield return x;} }")]
    [InlineData("class C { async IAsyncEnumerable<int> M(){int x=0;ref int y=ref x;y++;await Task.Yield();yield return x;} }")]
    [InlineData("class C { int[] a=new int[1]; async Task M(){foreach(ref int x in a.AsSpan()) x++;await Task.Yield();} }")]
    [InlineData("class C { int[] a=new int[1]; IEnumerable<int> M(){foreach(ref readonly int x in a.AsSpan()){int y=x;} yield break;} }")]
    [InlineData("class C { IEnumerable<int> M(){unsafe{int* p=null;}yield return 1;} }")]
    [InlineData("class C { IEnumerable<Type> M(){yield return typeof(int*);} }")]
    [InlineData("class C { unsafe IEnumerable<int> this[int*[] p]{get{yield return 1;}set{int* q=null;}} }")]
    public void Ref_and_unsafe_iterator_portions_start_in_csharp13(string declaration)
    {
        using var prior = Parse(declaration, "CSharp12");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp13", "CSharp14" })
        {
            using var current = Parse(declaration, profile);
            AssertAccepted(current);
        }
    }

    [Theory]
    [InlineData("unsafe class C { IEnumerable<int> M(){int* p=null;yield return 1;} }", "CSN2022")]
    [InlineData("unsafe class C { IEnumerable<int> M(){void F(){int* p=null;}yield return 1;} }", "CSN2022")]
    [InlineData("unsafe class C { IEnumerable<int> M(){Action f=()=>{int* p=null;};yield return 1;} }", "CSN2022")]
    [InlineData("class C { unsafe IEnumerable<int> M(int* p){yield break;} }", "CSN2022")]
    [InlineData("class C { unsafe IEnumerable<int> M(delegate*<void> p){yield break;} }", "CSN2022")]
    [InlineData("class C { unsafe IEnumerable<int> this[int* p]{get{yield break;}} }", "CSN2022")]
    [InlineData("class C { unsafe async Task M(int* p){} }", "CSN2052")]
    [InlineData("class C { unsafe async Task M(delegate*<void> p){} }", "CSN2052")]
    [InlineData("unsafe delegate Task D(int* p); unsafe class C { D M()=>async(int* p)=>{}; }", "CSN2052")]
    public void The_parser_checks_explicit_pointer_syntax(string declaration, string issue)
    {
        using var current = Parse(declaration, "CSharp13");
        Assert.False(current.Accepted);
        Assert.Contains(current.Issues, item => item.Code == issue);
    }

    [Theory]
    [InlineData("class C { IEnumerable<int> M(){unsafe void F(){int* p=null;}yield return 1;} }")]
    [InlineData("class C { IEnumerable<int> M(){Action f=()=>{unsafe{int* p=null;}};yield return 1;} }")]
    [InlineData("class C { unsafe async Task M(int*[] p){} }")]
    [InlineData("class C { async Task M(){unsafe{int* p=null;}await Task.Yield();} }")]
    [InlineData("class C { IEnumerable<int> M(){lock(this){yield return 1;}} }")]
    public void An_explicit_nested_unsafe_region_and_a_monitor_lock_are_admitted(string declaration)
    {
        using var current = Parse(declaration, "CSharp13");
        AssertAccepted(current);
    }

    [Fact]
    public void Ref_foreach_is_selectable_and_ordinary_foreach_keeps_its_node()
    {
        const string declaration = "class C { void M(Span<int> s){foreach(ref int x in s) x++; foreach(int y in s){}} }";
        using var earlier = Parse(declaration, "CSharp7_2");
        Assert.False(earlier.Accepted);
        using var current = Parse(declaration, "CSharp7_3");
        AssertAccepted(current);
        var tree = current.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Single(nodes, node => ReferenceForeachNode.Is(tree, node));
        Assert.Single(nodes, node => ForeachStatementNode.Is(tree, node));

        var builder = CSharp7_2Composition.CreateBuilder();
        using var added = builder.Add(ReferenceForeachModule.Instance).Build().Parse(Prefix + declaration, CSharp7_2Composition.Start);
        Assert.True(added.Success && !added.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp13").Profile);
        Assert.Contains("csharp13.ref-unsafe-in-iterators-async", profile.Features);
        Assert.DoesNotContain("csharp-13.0.ref-unsafe-in-iterators-async", profile.MissingFeatures);
    }

    [Fact]
    public void An_await_ref_foreach_edit_matches_a_fresh_parse()
    {
        const string body = "class C { async Task M(E e){ await foreach(int x in e) {} } void N(){} }";
        string before = Prefix + body;
        string after = before.Replace("foreach(int", "foreach(ref int", StringComparison.Ordinal);
        var request = new ParseRequest(after, "CSharp13", "ref-unsafe.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);
        var tree = changed.Tree;
        Assert.Single(Enumerable.Range(0, tree.NodeCount), node => AwaitReferenceForeachStatementEmbeddedStatementExtension.Is(tree, node));
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
        using var prior = CSharpParser.Parse(request with { Profile = "CSharp12" });
        Assert.False(prior.Accepted);
    }

    private static ParseDocument Parse(string declaration, string profile) =>
        CSharpParser.Parse(new(Prefix + declaration, profile, "ref-unsafe.cs", []));

    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
