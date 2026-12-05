using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10RecordStructTests
{
    [Theory]
    [InlineData("record struct R;")]
    [InlineData("record struct R() {};")]
    [InlineData("public readonly partial record struct R<T>(T X) where T : class;")]
    [InlineData("interface I { private readonly partial record struct R(int X); }")]
    [InlineData("record struct R(int X) : System.IComparable<R> { public int CompareTo(R other) => 0; }")]
    [InlineData("record struct R(int X) { int Y = 1; public int Z { get; set; } = 1; }")]
    [InlineData("record struct R(int X) { public R() : this(0) {} }")]
    [InlineData("record struct R { public R() {} }")]
    [InlineData("record struct R(int X) { public readonly int M() => X; }")]
    [InlineData("record struct R(in int X, params int[] Y);")]
    [InlineData("record class R(int X);")]
    [InlineData("partial record class R(int X); partial record class R {}")]
    [InlineData("System.Console.WriteLine(0); record struct R(int X);")]
    public void Explicit_record_kinds_start_in_csharp10(string source)
    {
        using var prior = Parse(source, "CSharp9");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp10");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("ref record struct R;")]
    [InlineData("record ref struct R;")]
    [InlineData("abstract record struct R;")]
    [InlineData("sealed record struct R;")]
    [InlineData("static record struct R;")]
    [InlineData("readonly record class R;")]
    [InlineData("record struct R(ref int X);")]
    [InlineData("record struct R(out int X);")]
    [InlineData("record struct R(this int X);")]
    [InlineData("record struct R(int X) : Base(X);")]
    [InlineData("record struct R(int X) { ~R() {} }")]
    [InlineData("record struct R { private R() {} }")]
    [InlineData("record struct R { public R(int x) : base() {} }")]
    [InlineData("record struct R(int X) { public R() { X = 0; } }")]
    [InlineData("record struct R(int X) { public R() : this() {} }")]
    [InlineData("record struct R(int X) { public virtual int M() => X; }")]
    [InlineData("record struct R { protected class T {} }")]
    [InlineData("record struct R { public int P { get; internal /* keep */ protected set; } }")]
    [InlineData("record struct R { unsafe fixed int F[1]; }")]
    [InlineData("record struct R(int X) { protected int M() => X; }")]
    public void Invalid_record_struct_forms_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp10");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Theory]
    [InlineData("record R(int X);", "CSharp9", "")]
    [InlineData("record R(int X);", "CSharp10", "")]
    [InlineData("record class R(int X);", "CSharp10", "class")]
    [InlineData("record struct R(int X);", "CSharp10", "struct")]
    public void The_typed_header_discriminates_record_kinds(string source, string profile, string keyword)
    {
        using var parsed = Parse(source, profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => RecordDeclarationNode.Is(tree, index));
        var record = RecordDeclarationNode.Create(tree, n);
        Assert.Equal("R", tree.GetText(record.Name.Index).ToString());
        Assert.Equal("(int X)", tree.GetText(record.Parameters.Value.Index).ToString());
        if (keyword.Length == 0)
            Assert.False(record.KindKeyword.HasValue);
        else
        {
            int kind = record.KindKeyword.Value.Index;
            Assert.Equal(keyword, tree.GetText(kind).ToString());
            Assert.Equal(keyword == "struct", RecordStructKindExplicitRecordKind.Is(tree, kind));
            Assert.Equal(keyword == "class", RecordClassKindExplicitRecordKind.Is(tree, kind));
        }
    }

    [Fact]
    public void Record_kinds_compose_over_csharp9()
    {
        const string source = "public readonly partial record struct R<T>(T X) where T : class;";
        var builder = CSharp9Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp9Composition.Start);
        using var current = builder.Add(RecordKindsModule.Instance).Build().Parse(source, CSharp9Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp10").Profile);
        Assert.Contains("csharp10.record-kinds", profile.Features);
        Assert.DoesNotContain("csharp-10.0.record-structs", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "record-struct.cs", []));
}
