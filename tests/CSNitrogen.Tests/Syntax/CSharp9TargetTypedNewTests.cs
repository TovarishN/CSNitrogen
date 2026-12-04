using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9TargetTypedNewTests
{
    [Theory]
    [InlineData("class C { C M() => new(); }")]
    [InlineData("class C { C(int value) {} C M() => new(value: 1); }")]
    [InlineData("class C { int P; C M() => new() { P = 1 }; }")]
    [InlineData("class C { C M() => new() { }; }")]
    [InlineData("class C { System.Collections.Generic.List<int> M() => new() { 1, 2, }; }")]
    [InlineData("class C { C P; C M() => new() { P = new() }; }")]
    [InlineData("class C { System.Exception M() => throw new(); }")]
    [InlineData("class C { C M(int x) => x switch { _ => new() }; }")]
    [InlineData("class C { C(System.Func<int,int> f) {} C M() => new(x => x); }")]
    [InlineData("class C { (int, int) M() => new(1, 2); }")]
    [InlineData("class C { int P; C(int a, int b) {} C M(int a, int b) => new(a, b) { P = 1 }; }")]
    [InlineData("class C { void M() { new(); } }")]
    [InlineData("class C { System.Collections.Generic.Dictionary<int,int> M() => new() { [1] = 2 }; }")]
    public void Target_typed_new_starts_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        using var latest = Parse(source, "CSharp14");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Fact]
    public void Typed_view_preserves_the_arguments_and_initializer()
    {
        const string source = "class C { int P; C(int value) {} C M() => new(value: 1) { P = 2 }; }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => TargetTypedNewExpressionExpression.Is(tree, n));
        var creation = TargetTypedNewExpressionExpression.Create(tree, index);
        Assert.Equal("(value: 1)", tree.GetText(creation.Arguments.Index).ToString());
        Assert.Equal("{ P = 2 }", tree.GetText(creation.Initializer.Value.Index).ToString());
    }

    [Fact]
    public void Explicit_tuple_array_keeps_the_same_syntax_tree()
    {
        const string source = "class A {} class B {} class C { object M() => new (A, B)[1]; }";
        foreach (var profile in new[] { "CSharp8", "CSharp9" })
        {
            using var parsed = Parse(source, profile);
            Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
            var tree = parsed.Tree;
            Assert.Single(Enumerable.Range(0, tree.NodeCount), n => SizedArrayExpressionExpression.Is(tree, n));
            Assert.DoesNotContain(Enumerable.Range(0, tree.NodeCount), n => TargetTypedNewExpressionExpression.Is(tree, n));
        }
    }

    [Theory]
    [InlineData("new(")]
    [InlineData("new() { P = }")]
    [InlineData("new(1,)")]
    public void Malformed_creation_reports_diagnostics(string expression)
    {
        using var parsed = Parse($"class C {{ C M() => {expression}; }}", "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Theory]
    [InlineData("new(a, b) ?? other", true)]
    [InlineData("new(a, b)?.P", false)]
    [InlineData("new(a, b) ? a : b", false)]
    public void Only_a_single_question_mark_can_begin_an_explicit_tuple_suffix(string expression, bool accepted)
    {
        using var parsed = Parse($"class C {{ C M(C a, C b, C other) => {expression}; }}", "CSharp9");
        Assert.Equal(accepted, parsed.Accepted);
        if (accepted)
        {
            var tree = parsed.Tree;
            Assert.Single(Enumerable.Range(0, tree.NodeCount), n => TargetTypedNewExpressionExpression.Is(tree, n));
        }
    }

    [Fact]
    public void Target_typed_creation_composes_over_object_initializers_without_tuples()
    {
        const string source = "class C { int P; C M() { return new() { P = 1 }; } }";
        var builder = CSharp3Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp3Composition.Start);
        using var current = builder.Add(TargetTypedNewModule.Instance).Build().Parse(source, CSharp3Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.target-typed-new", profile.Features);
        Assert.DoesNotContain("csharp-9.0.target-typed-new-expressions", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "target-typed-new.cs", []));
}
