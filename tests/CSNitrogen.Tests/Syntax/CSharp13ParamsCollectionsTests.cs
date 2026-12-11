using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp13ParamsCollectionsTests
{
    [Theory]
    [InlineData("using Values = int[]; class C { void M(params Values values) {} }")]
    [InlineData("class C { void M([A] params global::System.ReadOnlySpan<int> values) {} }")]
    [InlineData("class C { int this[params System.Collections.Generic.List<int>? values] => 0; }")]
    [InlineData("delegate int D(params System.ReadOnlySpan<int> values);")]
    [InlineData("class C(params System.ReadOnlySpan<int> values);")]
    [InlineData("class C { void M() { int F(params System.ReadOnlySpan<int> values) => 0; } }")]
    [InlineData("class C { void M(params scoped values) {} }")]
    public void Named_params_declarations_start_in_csharp12(string source)
    {
        using var prior = Parse(source, "CSharp11");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp12", "CSharp13", "CSharp14" })
        {
            using var current = Parse(source, profile);
            AssertAccepted(current);
            Assert.Single(Nodes(current.Tree), node =>
                NamedParamsParameterAdditionalParameterArray.Is(current.Tree, node));
        }
    }

    [Theory]
    [InlineData("class C { void M(params scoped System.ReadOnlySpan<int> values) {} }", false)]
    [InlineData("class C { void M() { var f = (int x = 1, [A] params scoped System.ReadOnlySpan<int> values) => x; } }", true)]
    public void Scoped_params_start_in_csharp13(string source, bool lambda)
    {
        using var prior = Parse(source, "CSharp12");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp13", "CSharp14" })
        {
            using var current = Parse(source, profile);
            AssertAccepted(current);
            Assert.Single(Nodes(current.Tree), node => ScopedParamsParameterNode.Is(current.Tree, node));
            Assert.Equal(lambda ? 1 : 0, Nodes(current.Tree).Count(node =>
                ScopedLambdaParamsParameterAdditionalLambdaParams.Is(current.Tree, node)));
        }
    }

    [Fact]
    public void Array_and_unscoped_lambda_nodes_keep_their_types()
    {
        const string source = """
            class C
            {
                void M(params int[] values) {}
                void N(params string[]? values) {}
                void L() { var f = (params System.ReadOnlySpan<int> values) => values.Length; }
            }
            """;
        foreach (var profile in new[] { "CSharp12", "CSharp13", "CSharp14" })
        {
            using var candidate = Parse(source, profile);
            AssertAccepted(candidate);
            var tree = candidate.Tree;
            Assert.Single(Nodes(tree), node => ParameterArrayNode.Is(tree, node));
            Assert.Single(Nodes(tree), node => AnnotatedParameterArrayAdditionalParameterArray.Is(tree, node));
            Assert.Single(Nodes(tree), node => LambdaParameterArrayNode.Is(tree, node));
        }
    }

    [Theory]
    [InlineData("class C { void M(scoped params System.ReadOnlySpan<int> values) {} }")]
    [InlineData("class C { void M(params System.ReadOnlySpan<int> values, int n) {} }")]
    [InlineData("class C { void M(params System.ReadOnlySpan<int> values = default) {} }")]
    [InlineData("static class C { static void M(this params System.ReadOnlySpan<int> values) {} }")]
    [InlineData("class C { void M(params scoped int[] values) {} }")]
    [InlineData("class C { void M(params int values) {} }")]
    [InlineData("class C { unsafe void M(params C* values) {} }")]
    [InlineData("class C { void M(params (int, int) values) {} }")]
    [InlineData("class C { void M() { var f = delegate(params System.ReadOnlySpan<int> values) {}; } }")]
    [InlineData("class C { void M() { var f = (params scoped System.ReadOnlySpan<int> values, int n) => n; } }")]
    [InlineData("class C { public static C operator +(params System.ReadOnlySpan<C> values) => default; }")]
    [InlineData("class C { public static explicit operator C(params scoped System.ReadOnlySpan<int> values) => default; }")]
    public void Invalid_spellings_or_owners_report_syntax_issues(string source)
    {
        using var candidate = Parse(source, "CSharp13");
        Assert.False(candidate.Accepted);
        Assert.NotEmpty(candidate.Issues);
    }

    [Fact]
    public void Composition_can_add_named_types_before_scoped_params()
    {
        const string named = "class C { void M(params V values) {} }";
        const string scoped = "class C { void M() { var f = (params scoped V values) => 0; } }";
        var builder = CSharp11Composition.CreateBuilder();
        using var prior = builder.Build().Parse(named, CSharp11Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        var namedOnly = builder.Add(NamedParamsTypesModule.Instance).Build();
        using var namedDeclaration = namedOnly.Parse(named, CSharp11Composition.Start);
        using var priorLambda = namedOnly.Parse(scoped, CSharp11Composition.Start);
        Assert.True(namedDeclaration.Success && !namedDeclaration.HasErrors);
        Assert.True(!priorLambda.Success || priorLambda.HasErrors);
        var collections = builder.Add(LambdaOptionalParametersModule.Instance)
            .Add(ScopedParamsCollectionsModule.Instance).Build();
        using var scopedLambda = collections.Parse(scoped, CSharp11Composition.Start);
        Assert.True(scopedLambda.Success && !scopedLambda.HasErrors);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp13").Profile);
        Assert.Contains("csharp13.params-collections", profile.Features);
        Assert.DoesNotContain("csharp-13.0.params-collections", profile.MissingFeatures);
    }

    [Fact]
    public void Incremental_scope_edit_matches_fresh_parsing()
    {
        const string before = "class C { void M() { var f = (params System.ReadOnlySpan<int> values) => values.Length; } }";
        const string after = "class C { void M() { var f = (params scoped System.ReadOnlySpan<int> values) => values.Length; } }";
        var request = new ParseRequest(after, "CSharp13", "params-collections.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "params-collections.cs", []));

    private static IEnumerable<int> Nodes(SyntaxTree tree) => Enumerable.Range(0, tree.NodeCount);

    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
