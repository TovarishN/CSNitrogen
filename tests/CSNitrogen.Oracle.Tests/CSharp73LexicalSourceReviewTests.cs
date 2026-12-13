using System.Numerics;
using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp73LexicalSourceReviewTests
{
    [Theory]
    [InlineData("/// <summary>\n")]
    [InlineData("/** <summary> */")]
    public void Annex_D_comment_spellings_are_compilation_unit_trivia(string comment)
    {
        const string declaration = "[A] class C {}";
        using var document = Parse(comment + declaration);

        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.Empty(document.Issues);
        var name = Assert.Single(document.Classes).Name;
        Assert.Equal("C", name.ToString());
        Assert.Equal(comment.Length + declaration.IndexOf('C'), name.Span.Start);
    }

    [Theory]
    [InlineData(0xfeefed, true)]
    [InlineData(0xfeefee, false)]
    public void Seventh_line_mapping_uses_the_portable_pdb_limit(int number, bool mapped)
    {
        string source = FormattableString.Invariant($"#line {number}\nclass C {{}}");
        using var document = Parse(source);
        var roslyn = CSharpSyntaxTree.ParseText(source, new(CSharpVersion));

        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        if (mapped)
        {
            Assert.Equal(new BigInteger(number - 1), Assert.Single(document.ExactLineMappings).LogicalLine);
            Assert.Empty(document.Issues);
            Assert.Empty(roslyn.GetDiagnostics());
        }
        else
        {
            Assert.Empty(document.ExactLineMappings);
            Assert.Equal("CSN1208", Assert.Single(document.Issues).Code);
            Assert.Equal("CS1687", Assert.Single(roslyn.GetDiagnostics()).Id);
        }
    }

    [Theory]
    [InlineData("F<T> && x", "F<T>", null)]
    [InlineData("F<T> || x", "F<T>", null)]
    [InlineData("F<T> & x", "F<T>", null)]
    [InlineData("F<T>[0]", "F<T>", null)]
    [InlineData("F<T> < x", "F<T>", null)]
    [InlineData("F<T> <= x", "F<T>", null)]
    [InlineData("F<T> >= x", "F<T>", null)]
    [InlineData("F<T> is int", "F<T>", null)]
    [InlineData("F<T> as object", "F<T>", null)]
    [InlineData("a.F<T> && x", "F<T>", null)]
    [InlineData("p->F<T> && x", "F<T>", null)]
    [InlineData("F<T> > x", null, "CS1525")]
    [InlineData("from x in F<T> select x", null, "CS1525")]
    [InlineData("from x in F<T> where P(x) select x", null, "CS1525")]
    [InlineData("from x in xs orderby F<T> descending select x", null, "CS1525")]
    [InlineData("from x in xs group F<T> by x", null, "CS1525")]
    [InlineData("F<T> + x", null, null)]
    [InlineData("(A < B, C > D)", null, null)]
    [InlineData("(A<B,C> D, E)", "A<B,C>", null)]
    [InlineData("M(out A<B,C> D, E)", "A<B,C>", null)]
    [InlineData("e is A<B> C", "A<B>", null)]
    public void Roslyn_generic_name_observations_for_lexical_ambiguity_review(
        string expression, string? genericName, string? diagnostic)
    {
        string source = $"unsafe class C {{ object M() => {expression}; }}";
        var tree = CSharpSyntaxTree.ParseText(source, new(CSharpVersion));

        string[] names = tree.GetRoot().DescendantNodes().OfType<GenericNameSyntax>()
            .Select(name => name.ToString()).ToArray();
        string[] expectedNames = genericName is null ? [] : [genericName];
        string[] expectedDiagnostics = diagnostic is null ? [] : [diagnostic];
        Assert.Equal(expectedNames, names);
        Assert.Equal(expectedDiagnostics, tree.GetDiagnostics().Select(issue => issue.Id).ToArray());
    }

    private const LanguageVersion CSharpVersion = LanguageVersion.CSharp7_3;

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "source-review.cs", []));
}
