using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp15UnionDeclarationTests
{
    [Theory]
    [InlineData("public union Choice(int, string);")]
    [InlineData("union Choice(int);")]
    [InlineData("readonly union Choice(int, string);")]
    [InlineData("public union Choice<T>(T, string?) where T : class;")]
    [InlineData("interface I {} union Choice(int, string) : I;")]
    [InlineData("interface I { readonly union Choice(int, string); }")]
    [InlineData("union Choice((int, string), string?, int[], System.Func<int>);")]
    [InlineData("union Choice(int, string) { public int Get() => 1; };")]
    [InlineData("file union Choice(int, string);")]
    [InlineData("namespace N; union Choice(int, string);")]
    [InlineData("if (Flag) { } union Choice(int, string);")]
    public void Union_declarations_are_available_in_CSharp15(string source)
    {
        using var older = Parse(source, "CSharp14");
        using var current = Parse(source);
        Assert.False(older.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Single(Unions(current.Tree));
    }

    [Fact]
    public void Case_lists_and_partial_bodies_keep_their_own_typed_views()
    {
        const string source = "[A] partial union Choice<T>(T, string?) where T : class; partial union Choice<T> { public int Get() => 1; class Nested {} }";
        using var document = Parse(source);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var nodes = Unions(tree).ToArray();
        Assert.Equal(2, nodes.Length);
        var declaration = UnionDeclarationNode.Create(tree, nodes[0]);
        Assert.Equal("Choice", tree.GetText(declaration.Name.Index).ToString());
        Assert.Equal("union", tree.GetText(declaration.Keyword.Index).ToString());
        Assert.Equal(2, declaration.Cases.Value.Types.Count);
        Assert.Equal("string?", tree.GetText(declaration.Cases.Value.Types[1].Index).ToString());
        Assert.True(declaration.Constraints.HasValue);
        var continuation = UnionDeclarationNode.Create(tree, nodes[1]);
        Assert.False(continuation.Cases.HasValue);
        var body = BracedUnionBodyNode.Create(tree, continuation.Body.Index);
        Assert.Equal(2, body.Members.Count);
        Assert.Empty(document.Classes);
    }

    [Theory]
    [InlineData("union Choice();")]
    [InlineData("union Choice(int,);")]
    [InlineData("union Choice(int first, string);")]
    [InlineData("union Choice(ref int, string);")]
    [InlineData("union Choice(void, string);")]
    [InlineData("union Choice(int, string) = default;")]
    [InlineData("ref union Choice(int, string);")]
    [InlineData("closed union Choice(int, string);")]
    public void Invalid_union_headers_are_rejected(string source)
    {
        using var document = Parse(source);
        Assert.False(document.Accepted);
        Assert.NotEmpty(document.Issues);
    }

    [Theory]
    [InlineData("union Choice;", "requires at least one case type", "Choice")]
    [InlineData("abstract union Choice(int, string);", "modifier is unavailable", "abstract")]
    [InlineData("static union Choice(int, string);", "modifier is unavailable", "static")]
    [InlineData("union Choice(int, string) { int value; }", "cannot declare an instance field", "int value;")]
    [InlineData("union Choice(int, string) { int P { get; set; } }", "cannot declare an instance field", "int P")]
    [InlineData("union Choice(int, string) { int P { get => field; set {} } }", "cannot declare an instance field", "int P")]
    [InlineData("union Choice(int, string) { int P => field; }", "cannot declare an instance field", "int P")]
    [InlineData("union Choice(int, string) { event System.Action E; }", "cannot declare an instance field", "event System.Action E;")]
    [InlineData("union Choice(int, string) { public Choice(double x) : this((int)x) {} }", "public constructor with one parameter", "(double x)")]
    [InlineData("union Choice(int, string) { public Choice(params int[] xs) : this(0) {} }", "public constructor with one parameter", "(params int[] xs)")]
    [InlineData("union Choice(int, string) { public Choice(int x, int y) {} }", "requires a this initializer", "Choice")]
    [InlineData("union Choice(int, string) { private Choice() : this(0) {} }", "constructor must be public", "Choice")]
    [InlineData("partial union Choice(int, string) { public partial int X {get;set;} public partial int X {get => 0; set;} }", "cannot declare an instance field", "int X")]
    public void Source_local_restrictions_preserve_diagnostic_spans(string source, string message, string spelling)
    {
        using var document = Parse(source);
        Assert.False(document.Accepted);
        var issue = Assert.Single(document.Issues, i => i.Message.Contains(message, StringComparison.Ordinal));
        Assert.Equal("CSN2010", issue.Code);
        Assert.Contains(spelling, source.Substring(issue.Span.Start, issue.Span.Length), StringComparison.Ordinal);
    }

    [Fact]
    public void Allows_computed_members_static_storage_and_delegating_constructors()
    {
        const string source = """
            union Choice(int, string) {
                const int Default = 1;
                static int count;
                static int P { get; set; }
                static event System.Action E;
                event System.Action Custom { add {} remove {} }
                public int Computed { get => 1; set {} }
                static Choice() {}
                public Choice() : this(0) {}
                private Choice(double x) : this((int)x) {}
                public Choice(int x, int y) : this(x+y) {}
            }
            """;
        using var document = Parse(source);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
    }

    [Fact]
    public void Partial_members_can_declare_and_implement_nonstoring_members()
    {
        const string source = """
            partial union Choice(int, string) {
                public partial int P { get; }
                public partial int P => 0;
                public partial event System.Action E;
                public partial event System.Action E { add {} remove {} }
                private partial Choice(int x, int y);
                private partial Choice(int x, int y) : this(x+y) {}
            }
            """;
        using var document = Parse(source);
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
    }

    [Fact]
    public void Union_picks_declaration_context_and_preserves_ordinary_identifier_contexts()
    {
        const string changed = "class @union {} class C { union Field; }";
        using var older = Parse(changed, "CSharp14");
        using var current = Parse(changed);
        Assert.True(older.Accepted, string.Join(" | ", older.Issues));
        Assert.False(current.Accepted);
        Assert.Single(Unions(current.Tree));

        const string unchanged = "class union {} class C { @union Field; @union Get() => Field; void M(int union) { union x = new union(); } }";
        using var ordinary = Parse(unchanged);
        Assert.True(ordinary.Accepted, string.Join(" | ", ordinary.Issues));
        Assert.Empty(Unions(ordinary.Tree));
    }

    [Fact]
    public void Maps_the_last_stable_CSharp15_syntax_inventory_entry()
    {
        const string feature = "csharp15.union-declarations";
        var older = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        var current = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp15").Profile);
        Assert.DoesNotContain(feature, older.Features);
        Assert.DoesNotContain("Grammars/UnionDeclarations.ngr", older.Grammars);
        Assert.Contains(feature, current.Features);
        Assert.Contains("Grammars/UnionDeclarations.ngr", current.Grammars);
        Assert.Empty(current.MissingFeatures);
        Assert.False(current.Complete);
        var incomplete = ProfileResolver.ResolveCustom("incomplete", [feature]);
        Assert.Null(incomplete.Profile);
        Assert.Contains(incomplete.Issues, issue =>
            issue.Code == "missing-requirement" && issue.Message.Contains("'baseline.members'", StringComparison.Ordinal));
    }

    private static ParseDocument Parse(string source, string profile = "CSharp15") =>
        CSharpParser.Parse(new(source, profile, "union.cs", []));

    private static IEnumerable<int> Unions(SyntaxTree tree) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => UnionDeclarationNode.Is(tree, node));
}
