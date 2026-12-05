using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9TypePatternTests
{
    [Theory]
    [InlineData("class C { int M(object x) { switch (x) { case int: return 1; default: return 0; } } }", "int")]
    [InlineData("class C { int M(object x, bool ok) => x switch { string when ok => 1, _ => 0 }; }", "string")]
    [InlineData("class C { int M(object x) => x switch { global::C => 1, _ => 0 }; }", "global::C")]
    [InlineData("class C { int M(object x) { switch (x) { case global::C: return 1; default: return 0; } } }", "global::C")]
    [InlineData("class C { int M(object x) => x switch { C[] => 1, _ => 0 }; }", "C[]")]
    [InlineData("class C { int M(object x) => x switch { System.Collections.Generic.List<int> => 1, _ => 0 }; }", "System.Collections.Generic.List<int>")]
    [InlineData("class C { int M(object x) => x switch { (int, int)[] => 1, _ => 0 }; }", "(int, int)[]")]
    [InlineData("class C { object P; bool M(C x) => x is { P: int }; }", "int")]
    [InlineData("class C { bool M((object, object) x) => x is (int, null); }", "int")]
    public void Definite_type_patterns_have_a_typed_view_from_csharp9(string source, string type)
    {
        using var prior = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);

        foreach (var profile in new[] { "CSharp9", "CSharp14" })
        {
            using var parsed = Parse(source, profile);
            Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
            var tree = parsed.Tree;
            int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => DesignationFreeTypePatternNode.Is(tree, n));
            var pattern = DesignationFreeTypePatternNode.Create(tree, index);
            Assert.Equal(type, tree.GetText(pattern.Type.Index).ToString());
        }
    }

    [Theory]
    [InlineData("class C { bool M(object x) => x is int; }")]
    [InlineData("class C { bool M(object x) => x is (int,int)[]?[]; }")]
    [InlineData("class C { bool M(object x) => x is int ? true : false; }")]
    [InlineData("class C { int M(object x) => x switch { int i => i, _ => 0 }; }")]
    [InlineData("class C { int M(object x) => x switch { int.MaxValue => 1, _ => 0 }; }")]
    [InlineData("class C { const int K = 1; int M(object x) => x switch { C.K => 1, _ => 0 }; }")]
    [InlineData("class C { const int K = 1; int M(object x) => x switch { global::C.K => 1, _ => 0 }; }")]
    [InlineData("class C { object P; bool M(C x) => x is { P: int when }; }")]
    [InlineData("class C { bool M((object, object) x) => x is (int when, null); }")]
    [InlineData("class C { object P; int M(C x) => x switch { { P: int when } => when, _ => 0 }; }")]
    [InlineData("class C { const int K = 1; int M(object x, bool ok) { switch (x) { case K when ok: return 1; default: return 0; } } }")]
    public void Existing_type_tests_and_constant_patterns_keep_their_shapes(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(Shape(prior), Shape(current));

        static (string Kind, Nitrogen.TextSpan Span)[] Shape(ParseDocument parsed) =>
            Enumerable.Range(0, parsed.Tree.NodeCount)
                .Select(n => (parsed.Tree.Language!.GetKindName(parsed.Tree.Kind(n)), parsed.Tree.Span(n)))
                .ToArray();
    }

    [Theory]
    [InlineData("int?")]
    [InlineData("string?")]
    [InlineData("int*")]
    [InlineData("void")]
    public void Invalid_type_patterns_report_errors(string type)
    {
        using var parsed = Parse($"class C {{ unsafe int M(object x) => x switch {{ {type} => 1, _ => 0 }}; }}", "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void A_terminal_generic_name_gets_a_definite_type_view()
    {
        const string source = "class C<T> { int M(object x) { switch (x) { case C<int>: return 1; default: return 0; } } }";
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        var tree = current.Tree;
        int pattern = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => DesignationFreeTypePatternNode.Is(tree, n));
        Assert.Equal("C<int>", tree.GetText(DesignationFreeTypePatternNode.Create(tree, pattern).Type.Index).ToString());
    }

    [Fact]
    public void The_type_pattern_module_composes_over_csharp8()
    {
        const string source = "class C { int M(object x) => x switch { int => 1, _ => 0 }; }";
        var builder = CSharp8Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(TypePatternsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.type-patterns", profile.Features);
        Assert.DoesNotContain("csharp-9.0.type-patterns", profile.MissingFeatures);
        Assert.DoesNotContain("csharp-9.0.pattern-matching-enhancements", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "type-patterns.cs", []));
}
