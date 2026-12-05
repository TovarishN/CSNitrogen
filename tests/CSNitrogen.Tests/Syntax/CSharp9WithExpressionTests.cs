using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9WithExpressionTests
{
    [Theory]
    [InlineData("r with {}")]
    [InlineData("r with { X = 1, Y = 2, }")]
    [InlineData("r with { @class = 1 }")]
    [InlineData("r with /* comment */ {}")]
    [InlineData("r with { X = x => x, Y = r switch { _ => 1 } }")]
    [InlineData("(r with {}).X")]
    [InlineData("r with {} is R")]
    [InlineData("r switch { _ => r with { X = r with {} } }")]
    public void With_expressions_start_in_csharp9(string expression)
    {
        using var prior = Parse(expression, "CSharp8");
        Assert.False(prior.Accepted);
        using var current = Parse(expression, "CSharp9");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("r with { 1 }")]
    [InlineData("r with { X.Y = 1 }")]
    [InlineData("r with { X = { X = 1 } }")]
    [InlineData("r with { [1] = 2 }")]
    [InlineData("r with {}!")]
    [InlineData("r is R with {}")]
    [InlineData("r is R value with {}")]
    [InlineData("r with { X = }")]
    [InlineData("r with {}.X")]
    [InlineData("r with {}?.X")]
    [InlineData("r with {}[0]")]
    [InlineData("r with\u200c {}")]
    public void Invalid_with_expressions_report_diagnostics(string expression)
    {
        using var parsed = Parse(expression, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Theory]
    [InlineData("r with {} with {}", "WithExpression", "r with {}")]
    [InlineData("r switch { _ => r } with {}", "WithExpression", "r switch { _ => r }")]
    [InlineData("r with {} switch { _ => r }", "SwitchExpression", "r")]
    [InlineData("a + b with {}", "AddExpression", "b")]
    [InlineData("a ?? b with {}", "NullCoalescingExpression", "b")]
    [InlineData("a..b with {}", "WithExpression", "a..b")]
    [InlineData("-r with {}", "WithExpression", "-r")]
    [InlineData("r as R with {}", "WithExpression", "r as R")]
    [InlineData("r with {} ..b", "RangeExpression", "r")]
    [InlineData("r with {} ..", "RangeFromExpression", "r")]
    public void The_with_receiver_obeys_switch_precedence(string expression, string rootKind, string receiver)
    {
        using var parsed = Parse(expression, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Contains(nodes, n => tree.Language!.GetKindName(tree.Kind(n)) == rootKind &&
            tree.GetText(n).SequenceEqual(expression));
        int with = nodes.First(n => WithExpressionExpression.Is(tree, n));
        Assert.Equal(receiver, tree.GetText(WithExpressionExpression.Create(tree, with).Receiver.Index).ToString());
    }

    [Fact]
    public void Typed_initializer_retains_names_values_and_the_trailing_comma()
    {
        using var parsed = Parse("r with { X = 1, Y = 2, }", "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => WithExpressionExpression.Is(tree, index));
        var expression = WithExpressionExpression.Create(tree, n);
        Assert.Equal("with", tree.GetText(expression.Keyword.Index).ToString());
        var members = expression.Initializer.Members.Value;
        Assert.Equal(2, members.Items.Count);
        Assert.Equal("X", tree.GetText(members.Items[0].Name.Index).ToString());
        Assert.Equal("2", tree.GetText(members.Items[1].Value.Index).ToString());
        Assert.True(members.Trailing.HasValue);
    }

    [Theory]
    [InlineData("with")]
    [InlineData("r.with")]
    [InlineData("r.@with")]
    [InlineData("with()")]
    public void With_remains_a_contextual_identifier(string expression)
    {
        using var parsed = Parse(expression, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.DoesNotContain(Enumerable.Range(0, parsed.Tree.NodeCount), n => WithExpressionExpression.Is(parsed.Tree, n));
    }

    [Fact]
    public void With_expressions_compose_without_the_record_declaration_module()
    {
        const string source = "class C { object M(object r) => r with { X = 1 }; }";
        var builder = CSharp8Composition.CreateBuilder();
        using var current = builder.Add(WithExpressionsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.with-expressions", profile.Features);
        Assert.DoesNotContain("csharp-9.0.records", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string expression, string profile) =>
        CSharpParser.Parse(new($"class C {{ object M() => {expression}; }}", profile, "with.cs", []));
}
