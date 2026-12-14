using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

/// <summary>
/// The <c>scan(TypeKeyword)</c> and <c>scan(AsyncModifier)</c> tests of the declaration grammars reject
/// type and async attempts whose header has no type keyword or no <c>async</c>. They must accept every
/// header the grammars accept, including attribute sections that hold brackets, keywords and comments.
/// </summary>
public class DeclarationHeaderScanTests
{
    [Theory]
    [InlineData("class D { }", "ClassDeclaration")]
    [InlineData("[A] public class D { }", "ClassDeclaration")]
    [InlineData("[A(\"]\")] [B(typeof(int[]))] internal sealed partial class D<T> : B where T : new() { }", "ClassDeclaration")]
    [InlineData("[A(\"int x;\")] /* struct */ new public static class D { }", "ClassDeclaration")]
    [InlineData("[A] // [\n public class D { }", "ClassDeclaration")]
    [InlineData("[A('[')] public class D { }", "ClassDeclaration")]
    [InlineData("[A(@\"]\"\"\")] public class D { }", "ClassDeclaration")]
    [InlineData("[A(\"\"\" ] \"\"\")] public class D { }", "ClassDeclaration")]
    [InlineData("public\u2000sealed\u3000class\u2000D { }", "ClassDeclaration")]
    [InlineData("public readonly ref partial struct S { }", "StructDeclaration")]
    [InlineData("unsafe struct S { }", "StructDeclaration")]
    [InlineData("public interface I { void M(); }", "InterfaceDeclaration")]
    [InlineData("[Flags] internal enum E : byte { A, B }", "EnumDeclaration")]
    [InlineData("public delegate void D(int x);", "DelegateDeclaration")]
    [InlineData("public sealed record R(int X);", "RecordDeclaration")]
    [InlineData("public readonly record struct P(int X);", "RecordDeclaration")]
    [InlineData("public record class Q(int X);", "RecordDeclaration")]
    [InlineData("partial record R { }", "RecordDeclaration")]
    [InlineData("public readonly ref partial struct S2 { }", "StructDeclaration")]
    [InlineData("[A(\"struct\")] public class D2 { }", "ClassDeclaration")]
    [InlineData("internal enum E2 : System.Int32 { A }", "NamedBaseEnumDeclaration")]
    [InlineData("public delegate ref int D3(int x);", "DelegateDeclaration")]
    public void Type_headers_still_parse_as_types(string member, string kind)
    {
        using var parsed = Parse(member);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(kind == "ClassDeclaration" ? 2 : 1, Count(parsed, kind));
    }

    [Theory]
    [InlineData("public int X;")]
    [InlineData("public Class Value;")]
    [InlineData("int classCount;")]
    [InlineData("public string @class;")]
    [InlineData("int[] values;")]
    [InlineData("[A(\"class\")] public int X;")]
    [InlineData("[A] public static void M() { }")]
    [InlineData("public C() { }")]
    [InlineData("~C() { }")]
    [InlineData("public event System.EventHandler Changed;")]
    [InlineData("public int this[int i] => i;")]
    [InlineData("public static implicit operator int(C c) => 0;")]
    [InlineData("System.Collections.Generic.List<int> items;")]
    public void Members_without_a_type_keyword_are_not_types(string member)
    {
        using var parsed = Parse(member);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        foreach (string kind in TypeKinds)
            Assert.Equal(kind == "ClassDeclaration" ? 1 : 0, Count(parsed, kind));
    }

    [Theory]
    [InlineData("public async System.Threading.Tasks.Task M() { await N(); }")]
    [InlineData("async void M() { await N(); }")]
    [InlineData("static async void M() { await N(); }")]
    [InlineData("[A(\"]\")] public async void M() { await N(); }")]
    public void Async_headers_still_parse_as_async_methods(string member)
    {
        using var parsed = Parse(member);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(1, Count(parsed, "AwaitExpression"));
    }

    [Theory]
    [InlineData("CSharp1")]
    [InlineData("CSharp2")]
    [InlineData("CSharp1Safe")]
    [InlineData("CSharp9")]
    [InlineData("CSharp15")]
    public void Every_profile_applies_the_type_scan(string profile)
    {
        using var type = Parse("[A] public class D { }", profile);
        Assert.True(type.Accepted, string.Join(" | ", type.Issues));
        Assert.Equal(2, Count(type, "ClassDeclaration"));
        using var field = Parse("[A] public int X;", profile);
        Assert.True(field.Accepted, string.Join(" | ", field.Issues));
        Assert.Equal(1, Count(field, "ClassDeclaration"));
    }

    private static ParseDocument Parse(string member, string profile = "CSharp15") =>
        CSharpParser.Parse(new($"class C {{ {member} }}", profile, "declaration-scan.cs", []));

    private static readonly string[] TypeKinds =
        ["ClassDeclaration", "StructDeclaration", "InterfaceDeclaration", "EnumDeclaration", "DelegateDeclaration", "RecordDeclaration"];

    /// <summary>The number of nodes whose kind name ends with <paramref name="kind"/>, the name without its module.</summary>
    private static int Count(ParseDocument parsed, string kind)
    {
        var tree = parsed.Tree;
        return Enumerable.Range(0, tree.NodeCount).Count(node =>
            tree.Language!.GetKindName(tree.Kind(node)) is { } name
            && (name == kind || name.EndsWith("." + kind, StringComparison.Ordinal)));
    }
}
