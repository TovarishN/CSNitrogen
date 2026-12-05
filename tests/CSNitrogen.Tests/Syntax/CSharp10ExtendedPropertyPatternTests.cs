using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10ExtendedPropertyPatternTests
{
    [Theory]
    [InlineData("class C { bool M(object x) => x is { A.B: 1 }; }")]
    [InlineData("class C { bool M(object x) => x is R(1, 2) { A.B: 1 }; }")]
    [InlineData("class C { bool M(object x) => x is { A.B: 1, C: { D.E: > 0 } }; }")]
    [InlineData("class C { bool M(object x) => x switch { { A.B: > 0 } and { A.C: 1 } => true, _ => false }; }")]
    [InlineData("class C { bool M(object x) { switch (x) { case { A.B: 1 } when x != null: return true; default: return false; } } }")]
    [InlineData("class C { bool M(object x) => x is { A./* member */@class.\\u03b1: not null, }; }")]
    [InlineData("class C { bool M(object x) => x is { A.B: > 0, A.B: < 10 }; }")]
    public void Dotted_property_paths_start_in_csharp10(string source)
    {
        using var prior = Parse(source, "CSharp9");
        Assert.False(prior.Accepted);
        using var parsed = Parse(source, "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Theory]
    [InlineData("x is { A..B: 1 }")]
    [InlineData("x is { A?.B: 1 }")]
    [InlineData("x is { A.B(): 1 }")]
    [InlineData("x is { A[0].B: 1 }")]
    [InlineData("x is { A<T>.B: 1 }")]
    [InlineData("x is { A::B: 1 }")]
    [InlineData("x is { A.: 1 }")]
    [InlineData("x is { A.B:: 1 }")]
    [InlineData("x is { not.B: 1 }")]
    [InlineData("x is { _./* comment */B: 1 }")]
    [InlineData("x is R(A.B: 1, C: 2)")]
    [InlineData("x is { A.B: R(D.E: 1, F: 2) }")]
    public void Invalid_member_paths_report_diagnostics(string expression)
    {
        using var parsed = Parse($"class C {{ bool M(object x) => {expression}; }}", "CSharp10");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_typed_property_name_retains_the_first_identifier_and_path_segments()
    {
        const string source = "class C { bool M(object x) => x is { A.B.@class: 1, Other: 2 }; }";
        using var parsed = Parse(source, "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var names = Enumerable.Range(0, tree.NodeCount)
            .Where(n => PropertyNameNode.Is(tree, n)).Select(n => PropertyNameNode.Create(tree, n)).ToArray();
        Assert.Equal(2, names.Length);
        Assert.Equal("A", tree.GetText(names[0].Name.Index).ToString());
        var tail = ExtendedPropertyNameTailPropertyNameTail.Create(tree, names[0].Tail.Value.Index);
        Assert.Equal(2, tail.Parts.Count);
        Assert.Equal("B", tree.GetText(tail.Parts[0].Index).ToString());
        Assert.Equal("@class", tree.GetText(tail.Parts[1].Index).ToString());
        Assert.Equal("Other", tree.GetText(names[1].Name.Index).ToString());
        Assert.False(names[1].Tail.HasValue);
    }

    [Theory]
    [InlineData("CSharp9")]
    [InlineData("CSharp10")]
    public void Simple_positional_labels_remain_available(string profile)
    {
        const string source = "class C { bool M(object x) => x is R(A: 1, B: 2) { C: 3 }; }";
        using var parsed = Parse(source, profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.DoesNotContain(Enumerable.Range(0, tree.NodeCount), n => ExtendedPropertyNameTailPropertyNameTail.Is(tree, n));
    }

    [Theory]
    [InlineData("@not.B")]
    [InlineData("@_.B")]
    [InlineData("n\\u006ft.B")]
    [InlineData("\\u005f.B")]
    [InlineData("A.not")]
    [InlineData("A._")]
    [InlineData("var.B")]
    public void Escaped_contextual_heads_and_contextual_tail_names_are_valid(string path)
    {
        using var parsed = Parse($"class C {{ bool M(object x) => x is {{ {path}: 1 }}; }}", "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void The_module_composes_over_csharp8_recursive_patterns()
    {
        const string source = "class C { bool M(object x) => x is { A.B: 1 }; }";
        var builder = CSharp8Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(ExtendedPropertyPatternsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp10").Profile);
        Assert.Contains("csharp10.extended-property-patterns", profile.Features);
        Assert.DoesNotContain("csharp-10.0.extended-property-patterns", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "extended-property-patterns.cs", []));
}
