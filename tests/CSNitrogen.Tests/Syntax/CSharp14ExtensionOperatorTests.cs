using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14ExtensionOperatorTests
{
    private const string Types = "public struct S { public int X; } public class C { public int X; } ";

    [Theory]
    [InlineData("extension(S){public static S operator +(S x,int y)=>x;}")]
    [InlineData("extension(S){public static S operator +(in S x,int y)=>x;}")]
    [InlineData("extension(S){public static S operator >>>(S x,int y)=>x;}")]
    [InlineData("extension(S){public static S operator ++(S x)=>x;}")]
    [InlineData("extension(S){public static S operator +(S x,int y)=>x;public static S operator checked +(S x,int y)=>x;}")]
    [InlineData("extension(ref S x){public void operator ++(){x.X++;}public void operator checked ++(){x.X++;}}")]
    [InlineData("extension(ref S x){public void operator +=(int y){x.X+=y;}public void operator checked +=(int y){x.X+=y;}}")]
    [InlineData("extension(ref S x){public void operator >>>=(int y){x.X>>>=y;}}")]
    [InlineData("extension(C x){public void operator +=(in int y){x.X+=y;}}")]
    [InlineData("extension(S){public static extern S operator +(S x,int y);}")]
    public void Extension_operators_start_in_csharp14(string block)
    {
        using var prior = CSharpParser.Parse(new(Source(block), "CSharp13", "extension-operators.cs", []));
        Assert.False(prior.Accepted);
        using var current = Parse(Source(block));
        AssertAccepted(current);
    }

    [Theory]
    [InlineData("extension(S){internal static S operator +(S x,int y)=>x;}")]
    [InlineData("extension(S){public static S operator *(S x)=>x;}")]
    [InlineData("extension(S){public static S operator +(ref S x,int y)=>x;}")]
    [InlineData("extension(S){public static implicit operator int(S x)=>0;}")]
    [InlineData("extension(C x){public static void operator +=(int y){}}")]
    [InlineData("extension(C x){private void operator +=(int y){}}")]
    [InlineData("extension(C x){public void operator ++(int y){}}")]
    [InlineData("extension(C x){public void operator +=(){}}")]
    [InlineData("extension(C x){public void operator +=(ref int y){}}")]
    [InlineData("extension(C x){public void operator checked <<=(int y){}}")]
    [InlineData("extension(C){public void operator ++(){}}")]
    [InlineData("extension(int x){public void operator ++(){}}")]
    [InlineData("extension(C x){public void operator ++();}")]
    [InlineData("extension(C x){public extern void operator ++(){}}")]
    public void Invalid_operator_declarations_report_issues(string block)
    {
        using var result = Parse(Source(block));
        Assert.False(result.Accepted);
        Assert.NotEmpty(result.Issues);
    }

    [Fact]
    public void Instance_operators_stay_inside_extension_blocks()
    {
        const string ordinary = "public class C { public void operator ++() {} }";
        using var prior = Parse(ordinary);
        Assert.False(prior.Accepted);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        Assert.Contains("csharp14.extension-operators", profile.Features);
        Assert.DoesNotContain("csharp-14.0.extension-operators", profile.MissingFeatures);
        Assert.Contains("csharp-14.0.user-defined-compound-assignment-operators", profile.MissingFeatures);
    }

    [Fact]
    public void Checked_instance_operator_edit_matches_a_fresh_parse()
    {
        string before = Source("extension(ref S x){public void operator +=(int y){x.X+=y;}}");
        string after = before.Replace("operator +=", "operator checked +=", StringComparison.Ordinal);
        var request = new ParseRequest(after, "CSharp14", "extension-operators.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);

        var tree = changed.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => InstanceOperatorDeclarationNode.Is(tree, node));
        Assert.True(InstanceOperatorDeclarationNode.Create(tree, index).Checked.HasValue);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static string Source(string block) => Types + "public static class E {" + block + "}";
    private static ParseDocument Parse(string source) => CSharpParser.Parse(new(source, "CSharp14", "extension-operators.cs", []));
    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
