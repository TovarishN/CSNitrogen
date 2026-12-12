using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14ExtensionMemberTests
{
    [Theory]
    [InlineData("static class E { extension(string s){public int Length2()=>s.Length;} }")]
    [InlineData("static class E { extension(string s){public int P=>s.Length; public int Size{get=>s.Length;}} }")]
    [InlineData("static class E { extension(string){public static int Number()=>1;public static string Default=>\"x\";} }")]
    [InlineData("static class E { extension<T>(T[] a) where T:class {public T First()=>a[0];} }")]
    [InlineData("static class E { extension(ref int n){public void Inc()=>n++;} }")]
    [InlineData("static class E { extension(ref readonly int n){public int Copy()=>n;} }")]
    [InlineData("static class E { extension(in int n){public int Copy()=>n;} }")]
    [InlineData("ref struct R {} static class E { extension(scoped R r){public void M(){}} }")]
    [InlineData("static class E { extension(scoped ref int n){public void Inc()=>n++;} }")]
    [InlineData("class A : System.Attribute {} static class E { extension([A] string){public static int M()=>0;} }")]
    [InlineData("static class E { extension(string s){public extern int P{get;} public extern int M();} }")]
    [InlineData("static class E { extension(string s){public async System.Threading.Tasks.Task M(){await System.Threading.Tasks.Task.Yield();}} }")]
    [InlineData("static class E { extension(string s) {}; }")]
    public void Extension_blocks_start_in_csharp14(string source)
    {
        using var prior = Parse(source, "CSharp13");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp14");
        AssertAccepted(current);
        Assert.Single(Blocks(current.Tree));
    }

    [Theory]
    [InlineData("class E { extension(string s){public int M()=>0;} }")]
    [InlineData("static class E<T> { extension(string s){public int M()=>0;} }")]
    [InlineData("class C { public static class E { extension(string s){public int M()=>0;} } }")]
    [InlineData("static class E { extension(string){public int M()=>0;} }")]
    [InlineData("static class E { extension(in int){public static int M()=>0;} }")]
    [InlineData("static class E { extension(out int n){public void M(){}} }")]
    [InlineData("static class E { extension(this int n){public void M(){}} }")]
    [InlineData("static class E { extension(ref string s){public int M()=>0;} }")]
    [InlineData("static class E { public extension(string s){} }")]
    [InlineData("static class E { extension(string s){int q;} }")]
    [InlineData("static class E { extension(string s){extension(int n){}} }")]
    [InlineData("static class E { extension(string s){public int P{get;set;}} }")]
    [InlineData("static class E { extension(string s){public int P{get=>0;init{}}} }")]
    [InlineData("static class E { extension(string s){public int P{get=>0;set{}} = 1;} }")]
    [InlineData("static class E { extension(string s){public int M();} }")]
    [InlineData("static class E { extension(string s){public virtual int M()=>0;} }")]
    [InlineData("static class E { extension(string s){public int E()=>0;} }")]
    [InlineData("static class E { extension(string s){public static int M(this int i)=>0;} }")]
    [InlineData("interface I { int P{get;} } static class E { extension(string s){int I.P=>0;} }")]
    [InlineData("static class E { extension(string s) where T:class {} }")]
    public void Invalid_extension_declarations_report_issues(string source)
    {
        using var current = Parse(source, "CSharp14");
        Assert.False(current.Accepted);
        Assert.NotEmpty(current.Issues);
    }

    [Theory]
    [InlineData("class extension {}")]
    [InlineData("class C<extension> {}")]
    public void The_unescaped_type_name_is_reserved_in_csharp14(string source)
    {
        using var prior = Parse(source, "CSharp13");
        AssertAccepted(prior);
        using var current = Parse(source, "CSharp14");
        Assert.False(current.Accepted);
    }

    [Fact]
    public void Contextual_identifier_and_classic_extension_method_keep_their_nodes()
    {
        const string source = """
            class @extension { public @extension(int x) {} }
            class C { int extension(int x) => x; }
            static class E { public static int Classic(this string x) => x.Length; }
            """;
        foreach (var profile in new[] { "CSharp13", "CSharp14" })
        {
            using var current = Parse(source, profile);
            AssertAccepted(current);
            Assert.Empty(Blocks(current.Tree));
            Assert.Equal(2, Enumerable.Range(0, current.Tree.NodeCount)
                .Count(node => MethodDeclarationNode.Is(current.Tree, node)));
        }
    }

    [Fact]
    public void Extension_members_are_selectable_over_csharp13()
    {
        const string source = "static class E { extension(string s){public int Size=>s.Length;} }";
        var builder = CSharp13Composition.CreateBuilder();
        using var current = builder.Add(ExtensionMembersModule.Instance).Build().Parse(source, CSharp13Composition.Start);
        Assert.True(current.Success && !current.HasErrors);
        var node = Assert.Single(Blocks(current.Tree));
        Assert.True(ExpressionBodiedPropertyMemberDeclarationExtension.Is(current.Tree,
            ExtensionBlockNode.Create(current.Tree, node).Members[0].Body.Index));

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        Assert.Contains("csharp14.extension-members", profile.Features);
        Assert.DoesNotContain("csharp-14.0.extension-methods-and-properties", profile.MissingFeatures);
        Assert.DoesNotContain("csharp-14.0.extension-operators", profile.MissingFeatures);
    }

    [Fact]
    public void Editing_a_receiver_name_matches_a_fresh_parse()
    {
        const string before = "static class E { extension(string s){public static int M()=>1;} } class C {}";
        const string after = "static class E { extension(string){public static int M()=>1;} } class C {}";
        var request = new ParseRequest(after, "CSharp14", "extensions.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);
        var index = Assert.Single(Blocks(changed.Tree));
        Assert.False(ExtensionBlockNode.Create(changed.Tree, index).Receiver.Name.HasValue);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "extensions.cs", []));

    private static IEnumerable<int> Blocks(SyntaxTree tree) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => ExtensionBlockNode.Is(tree, node));

    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
