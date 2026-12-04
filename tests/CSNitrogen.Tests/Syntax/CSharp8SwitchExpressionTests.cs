using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8SwitchExpressionTests
{
    [Fact]
    public void Baseline_expression_fragments_can_be_composed_without_core()
    {
        var builder = new LanguageBuilder();
        builder.Add(LexicalModule.Instance);
        builder.Add(NamesTypesModule.Instance);
        builder.Add(ExpressionsModule.Instance);
        var language = builder.Build();

        using var parsed = language.Parse("(1+2)", ExpressionsModule.ExpressionFragment);
        Assert.True(parsed.Success && !parsed.HasErrors);
    }

    [Theory]
    [InlineData("class C { int M(int x) => x switch { 0 => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x) => x switch {}; }")]
    [InlineData("class C { const int N = 0; int M(int x) => x switch { N => 1, _ => 2, }; }")]
    [InlineData("class C { const int N = 0; int M(int x) => x switch { (N) => 1, _ => 2 }; }")]
    [InlineData("class C { const int when = 0; int M(int x) => x switch { when => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool b) => x switch { 0 when b => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool a, bool b) => x switch { 0 when a && b => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool a, bool b) => x switch { 0 when a && (b) => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool b) => x switch { 0 when (b ? true : false) => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool b) => x switch { 0 when x switch { _ => b } => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool b) => x switch { 0 when Test(n => n > 0) && b => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x, bool b) => x switch { 0 when Test(async n => await n.F()) && b => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x) => x switch { 0 when table[n => n] => 1, _ => 2 }; }")]
    [InlineData("class C { int M(int x) => x switch { 0 when (new C { F = n => n }).F(x) => 1, _ => 2 }; }")]
    [InlineData("class C { object M(object x) => (x switch { _ => x })?.ToString(); }")]
    [InlineData("class C { int M(object x) => x switch { string { Length: var n } text when n > 0 => n, _ => 0 }; }")]
    [InlineData("class C { int M(int x, int y) => (x,y) switch { (0,0) => 1, var (a,b) when a != b => 2, _ => 3 }; }")]
    [InlineData("class C { object M(object x) => x switch { null => throw new System.Exception(), _ => x }; }")]
    [InlineData("class C { System.Func<int,int> M(int x) => x switch { _ => y => y }; }")]
    [InlineData("class C { int M(int x) => x switch { _ => 1 } switch { _ => 2 }; }")]
    public void Switch_expressions_start_in_csharp8(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp8");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        using var latest = Parse(source, "CSharp14");
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("x switch { , }")]
    [InlineData("x switch { _ => }")]
    [InlineData("x switch { _ => 1,, }")]
    [InlineData("x switch { _ : 1 }")]
    [InlineData("x switch { default => 1 }")]
    [InlineData("x switch { 0 when => 1 }")]
    [InlineData("x switch { 0 when b = c => 1 }")]
    [InlineData("x switch { 0 when b ? true : false => 1 }")]
    [InlineData("x switch { _ => ref y }")]
    [InlineData("x switch { var when => 1 }")]
    [InlineData("x switch { _ => y }.Member")]
    [InlineData("x switch { _ => y }?.Member")]
    [InlineData("x is int switch { _ => 1 }")]
    [InlineData("x as string switch { _ => 1 }")]
    [InlineData("x switch { _ => 1 }..0")]
    [InlineData("x switch { nameof(C) v => 1 }")]
    [InlineData("x switch { nameof(C) { } => 1 }")]
    [InlineData("x switch { var(1) => 1 }")]
    [InlineData("x switch { _(1) when true => 1 }")]
    [InlineData("x switch { _ d => 1 }")]
    [InlineData("x switch { _ { D: 1 } => 1 }")]
    [InlineData("x switch { { D: _ d } => 1 }")]
    public void Invalid_switch_expression_shapes_are_rejected(string expression)
    {
        using var parsed = Parse($"class C {{ object M(object x) => {expression}; }}", "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void A_switch_expression_is_not_a_statement_expression()
    {
        using var parsed = Parse("class C { void M(int x) { x switch { _ => M(x) }; } }", "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("x * y switch { _ => 1 }", "MultiplyExpression", "y")]
    [InlineData("x..y switch { _ => 1 }", "SwitchExpression", "x..y")]
    [InlineData("(x + y) switch { _ => 1 }", "SwitchExpression", "(x + y)")]
    [InlineData("x switch { _ => 1 } + y", "AddExpression", "x")]
    public void Switch_binds_between_range_and_multiplication(string expression, string outerKind, string governing)
    {
        using var parsed = Parse($"class C {{ object M(int x, int y) => {expression}; }}", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Contains(nodes, n => tree.Language!.GetKindName(tree.Kind(n)) == outerKind &&
            tree.GetText(n).SequenceEqual(expression));
        int switchNode = Assert.Single(nodes, n => SwitchExpressionExpression.Is(tree, n));
        Assert.Equal(governing,
            tree.GetText(SwitchExpressionExpression.Create(tree, switchNode).Governing.Index).ToString());
    }

    [Theory]
    [InlineData("x switch { nameof(C) => 1, _ => 0 }", "nameof(C)")]
    [InlineData("x switch { nameof(C) + \"x\" => 1, _ => 0 }", "nameof(C) + \"x\"")]
    [InlineData("x switch { { S: nameof(C) + \"x\" } => 1, _ => 0 }", "nameof(C) + \"x\"")]
    public void Nameof_in_patterns_remains_a_constant_expression(string expression, string constant)
    {
        using var parsed = Parse($"class C {{ string S; int M(object x) => {expression}; }}", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.DoesNotContain(nodes, n => PositionalPatternNode.Is(tree, n));
        Assert.Contains(nodes, n => ConstantSubpatternNode.Is(tree, n) && tree.GetText(n).SequenceEqual(constant));
    }

    [Theory]
    [InlineData("@nameof")]
    [InlineData("@var")]
    [InlineData("@_")]
    public void Escaped_contextual_names_can_head_a_positional_pattern(string name)
    {
        using var parsed = Parse($"class C {{ int M(object x) => x switch {{ {name}(1) => 1, _ => 0 }}; }}", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int pattern = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => PositionalPatternNode.Is(tree, n));
        Assert.Equal(name, tree.GetText(PositionalPatternNode.Create(tree, pattern).Type.Value.Index).ToString());
    }

    [Theory]
    [InlineData("N * M", "N * M")]
    [InlineData("C.N * C.M", "C.N * C.M")]
    [InlineData("N * M + 1", "N * M + 1")]
    [InlineData("(N * M, M)", "N * M")]
    public void Named_multiplication_in_patterns_stays_a_constant(string pattern, string constant)
    {
        using var parsed = Parse($"class C {{ const int N = 1, M = 2; int Match(object x) => x switch {{ {pattern} => 1, _ => 0 }}; }}", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.Contains(Enumerable.Range(0, tree.NodeCount),
            n => ConstantSubpatternNode.Is(tree, n) && tree.GetText(n).SequenceEqual(constant));
    }

    [Fact]
    public void Arm_views_retain_guard_arrow_and_value_spans()
    {
        const string source = "class C { object M(int x, bool b) => x switch { 0 when b => x, _ => x + 1, }; }";
        using var parsed = Parse(source, "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => SwitchExpressionExpression.Is(tree, n));
        var list = SwitchExpressionExpression.Create(tree, node).Arms.Value;
        Assert.Equal(2, list.Items.Count);
        var first = list.Items[0];
        Assert.Equal("0", tree.GetText(first.Pattern.Index).ToString());
        Assert.Equal("b", tree.GetText(first.Guard.Value.Condition.Index).ToString());
        Assert.Equal("=>", tree.GetText(first.Arrow.Index).ToString());
        Assert.Equal("x", tree.GetText(first.Value.Index).ToString());
        Assert.False(list.Items[1].Guard.HasValue);
        Assert.EndsWith(",", tree.GetText(list.Index).ToString());
    }

    [Fact]
    public void Switch_expression_grammar_composes_over_recursive_patterns()
    {
        const string source = "class C { int M(int x, bool b) => x switch { 1 when b => 0, _ => 1 }; }";
        var builder = CSharp7_3Composition.CreateBuilder().Add(RecursivePatternsModule.Instance);
        using var prior = builder.Build().Parse(source, CSharp7_3Composition.Start);
        using var current = builder.Add(SwitchExpressionsModule.Instance).Build().Parse(source, CSharp7_3Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp8").Profile);
        Assert.Contains("csharp8.switch-expressions", profile.Features);
        Assert.DoesNotContain("csharp-8.0.switch-expressions", profile.MissingFeatures);
    }

    [Theory]
    [InlineData("class C { int M(int x) => x switch { _ =>")]
    [InlineData("class C { int M(int x, bool b) => x switch { _ when b")]
    [InlineData("class C { int M(int x, bool b) => x switch { { A:")]
    public void Incomplete_arms_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp8");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "switch-expressions.cs", []));
}
