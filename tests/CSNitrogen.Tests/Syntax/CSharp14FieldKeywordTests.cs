using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14FieldKeywordTests
{
    [Theory]
    [InlineData("class C { int P => field; }", 1)]
    [InlineData("class C { int P {get=>field;set=>field=value;} = 1; }", 2)]
    [InlineData("class C { int P {get=>1;set;} = 1; }", 0)]
    [InlineData("class C { int P {get;set=>field=value;} = 1; }", 1)]
    [InlineData("class C { int P {get=>1;init;} = 1; }", 0)]
    [InlineData("class C { int P {get{int F()=>field;System.Func<int> f=()=>field;return F()+f();}} }", 2)]
    [InlineData("class C { int field; int P=>this.field + @field + field; }", 1)]
    [InlineData("class A:System.Attribute { public A(int p){} } class C { int P{[A(field)] get=>1;} }", 1)]
    [InlineData("interface I { static int P=>field; }", 1)]
    [InlineData("partial class C { public partial int P{get;} public partial int P{get=>field;} = 1; }", 1)]
    public void The_parser_recognizes_backing_field_expressions_and_mixed_accessors(string source, int fieldCount)
    {
        using var candidate = Parse(source, "CSharp14");
        AssertAccepted(candidate);
        Assert.Equal(fieldCount, Fields(candidate.Tree).Count());
    }

    [Theory]
    [InlineData("class C { int field; int M()=>field; }")]
    [InlineData("class C { int field; int this[int i]=>field; int this[string s]{get=>field;} }")]
    [InlineData("class C { static int field; int P{get;} = field; }")]
    [InlineData("class C { int field; int P=>@field; }")]
    [InlineData(@"class C { int field; int P=>f\u0069eld; }")]
    [InlineData("class field {} class C { object P=>typeof(field); }")]
    [InlineData("class C { int field; event System.Action E { add{field++;} remove{field--;} } }")]
    [InlineData("class C { int P{get{object v=1;return v is int field ? 1 : 0;}} }")]
    public void Ordinary_field_identifiers_keep_their_existing_shape(string source)
    {
        using var candidate = Parse(source, "CSharp14");
        AssertAccepted(candidate);
        Assert.Empty(Fields(candidate.Tree));
    }

    [Theory]
    [InlineData("class C { int P{get=>1;} = 1; }")]
    [InlineData("class C { int P{get{int field=1;return field;}} }")]
    [InlineData("class C { int P{get{int F(int field)=>0;return F(1);}} }")]
    [InlineData("class C { int P{get{int field()=>0;return 0;}} }")]
    [InlineData("interface I { int P=>field; }")]
    [InlineData("class C { ref int P=>ref field; }")]
    [InlineData("static class E { extension(string s){public int P=>field;} }")]
    [InlineData("struct C { int P{get=>field;} = 1; }")]
    public void Direct_declaration_restrictions_are_checked(string source)
    {
        using var candidate = Parse(source, "CSharp14");
        Assert.False(candidate.Accepted);
        Assert.NotEmpty(candidate.Issues);
    }

    [Fact]
    public void Previous_profiles_keep_field_as_an_identifier()
    {
        const string source = "class C { int field; int P=>field; }";
        using var prior = Parse(source, "CSharp13");
        AssertAccepted(prior);
        Assert.Empty(Fields(prior.Tree));
        using var mixed = Parse("class C { int P{get=>1;set;} }", "CSharp13");
        Assert.False(mixed.Accepted);

        var builder = CSharp13Composition.CreateBuilder().Add(FieldKeywordModule.Instance);
        using var composed = builder.Build().Parse(source, CSharp13Composition.Start);
        Assert.True(composed.Success && !composed.HasErrors);
        Assert.Single(Fields(composed.Tree));
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        Assert.DoesNotContain("csharp-14.0.field-keyword-in-properties", profile.MissingFeatures);
    }

    [Fact]
    public void Removing_the_escape_incrementally_matches_a_fresh_parse()
    {
        const string before = "class C { int field; int P=>@field; void M(){} }";
        const string after = "class C { int field; int P=>field; void M(){} }";
        var request = new ParseRequest(after, "CSharp14", "field-keyword.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);
        Assert.Empty(Fields(original.Tree));
        Assert.Single(Fields(changed.Tree));
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "field-keyword.cs", []));

    private static IEnumerable<int> Fields(SyntaxTree tree) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => BackingFieldExpressionExpression.Is(tree, node));

    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
