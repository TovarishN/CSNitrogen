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

    [Theory]
    [InlineData("F<T> && x", "AndExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T> || x", "OrExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T> & x", "BitAndExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T>[0]", "ElementExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T> < x", "LessExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T> <= x", "LessEqualExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T>>=x", "GreaterEqualExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T> /* gap */ >= x", "GreaterEqualExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T> is int", "IsExpression", "GenericNameExpression", "F<T>")]
    [InlineData("F<T> as object", "AsExpression", "GenericNameExpression", "F<T>")]
    [InlineData("a.F<T> && x", "AndExpression", "GenericMemberExpression", "a.F<T>")]
    [InlineData("base.F<T> && x", "AndExpression", "GenericBaseMemberExpression", "base.F<T>")]
    [InlineData("int.F<T> && x", "AndExpression", "GenericPredefinedMemberExpression", "int.F<T>")]
    [InlineData("p->F<T> && x", "AndExpression", "GenericPointerMemberExpression", "p->F<T>")]
    [InlineData("F<A<B>> && x", "AndExpression", "GenericNameExpression", "F<A<B>>")]
    [InlineData("x is A<B>> y", "GreaterExpression", "GenericTypeName", "A<B>")]
    public void Seventh_followers_keep_the_generic_operand_tree(
        string expression, string ownerKind, string nameKind, string spelling)
    {
        string source = $"unsafe class C {{ object M() => {expression}; }}";
        using var document = Parse(source);

        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        string Kind(int node) => tree.Language!.GetKindName(tree.Kind(node));
        int nameNode = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => Kind(node) == nameKind && tree.GetText(node).SequenceEqual(spelling.AsSpan()));

        int owner = tree.Parent(nameNode);
        while (owner >= 0 && Kind(owner) != ownerKind)
            owner = tree.Parent(owner);
        Assert.True(owner >= 0, $"Expected {nameKind} inside {ownerKind}.");
    }

    [Theory]
    [InlineData("F<T> + x", true)]
    [InlineData("F<T>>x", true)]
    [InlineData("F<T> island", true)]
    [InlineData("F<T> > x", false)]
    [InlineData("from x in F<T> select x", false)]
    [InlineData("from x in F<T> where P(x) select x", false)]
    [InlineData("from x in xs orderby F<T> descending select x", false)]
    [InlineData("from x in xs group F<T> by x", false)]
    public void Other_followers_keep_the_roslyn_ambiguity_boundary(string expression, bool accepted)
    {
        string source = $"class C {{ object M() => {expression}; }}";
        var roslyn = CSharpSyntaxTree.ParseText(source, new(CSharpVersion));
        using var document = Parse(source);

        Assert.Equal(accepted, !roslyn.GetDiagnostics().Any());
        Assert.Empty(roslyn.GetRoot().DescendantNodes().OfType<GenericNameSyntax>());
        Assert.Equal(accepted, document.Accepted);
        if (accepted)
        {
            var tree = document.Tree;
            Assert.DoesNotContain(Enumerable.Range(0, tree.NodeCount), node =>
                tree.Language!.GetKindName(tree.Kind(node)) == "GenericNameExpression");
        }
    }

    [Theory]
    [InlineData("CSharp6", false)]
    [InlineData("CSharp7", true)]
    [InlineData("CSharp14", true)]
    public void New_followers_start_at_the_seventh_profile_and_carry_forward(string profile, bool accepted)
    {
        using var document = CSharpParser.Parse(new("class C { object M() => F<T> && x; }", profile, "source-review.cs", []));

        Assert.Equal(accepted, document.Accepted);
    }

    [Theory]
    [InlineData("")]
    [InlineData("a#b.cs")]
    public void Line_mapping_filenames_follow_roslyn(string file)
    {
        string source = $"#line 10 \"{file}\"\nclass C {{}}";
        using var document = Parse(source);
        var roslyn = CSharpSyntaxTree.ParseText(source, new(CSharpVersion));

        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.Empty(roslyn.GetDiagnostics());
        Assert.Equal(file, Assert.Single(document.ExactLineMappings).File);
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is A<B> y; }", "A<B>")]
    [InlineData("class C { void M(object x) { switch(x) { case A<B> y: break; } } }", "A<B>")]
    [InlineData("class C { void M() { F(out A<B,C> x, y); } }", "A<B,C>")]
    [InlineData("class C { void M() { (A<B,C> x, int y) = F(); } }", "A<B,C>")]
    public void Declaration_contexts_retain_generic_types(string source, string type)
    {
        using var document = Parse(source);
        var roslyn = CSharpSyntaxTree.ParseText(source, new(CSharpVersion));

        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.Empty(roslyn.GetDiagnostics());
        Assert.Equal(type, Assert.Single(roslyn.GetRoot().DescendantNodes().OfType<GenericNameSyntax>()).ToString());
        var tree = document.Tree;
        Assert.Single(Enumerable.Range(0, tree.NodeCount), node =>
            tree.Language!.GetKindName(tree.Kind(node)) == "GenericTypeName" &&
            tree.GetText(node).SequenceEqual(type.AsSpan()));
    }

    [Fact]
    public void Roslyn_reports_a_declaration_expression_in_an_ordinary_tuple_value()
    {
        const string source = "struct A<T,U> {} class C { object M() => (A<int,int> x, 0); }";
        Assert.Contains(Oracle.Observe(source, CSharpVersion).CompilationDiagnostics, issue => issue.Id == "CS8185");
    }

    private const LanguageVersion CSharpVersion = LanguageVersion.CSharp7_3;

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "source-review.cs", []));
}
