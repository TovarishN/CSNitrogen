using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp7PatternTests
{
    [Theory]
    [InlineData("class C { bool M(object o)=>o is int x && x>0; }")]
    [InlineData("class C { bool M(object o)=>o is var x; }")]
    [InlineData("class C { bool M(object o)=>o is int _; }")]
    [InlineData("class C { bool M(object o)=>o is (int,int)[] pair; }")]
    [InlineData("class C { bool M(object o)=>o is int when; }")]
    [InlineData("class C { bool M(object o)=>o is null ? true : false; }")]
    [InlineData("class C { bool M(object o)=>o is -1; }")]
    [InlineData("class C { const int N=1; bool M(object o)=>o is N+1; }")]
    [InlineData("class C { const int N=1; bool M(object o)=>o is N<<2; }")]
    [InlineData("class C { const int N=1,K=2; bool M(object o)=>o is N*K; }")]
    [InlineData("class C { const int N=1; bool M(object o)=>o is N*2; }")]
    [InlineData("class C { const int N=1; bool M(object o)=>o is global::C.N*2; }")]
    [InlineData("class F<T>{public const int N=1;} class C { bool M(object o)=>o is F<int>.N*2; }")]
    [InlineData("unsafe class C { bool M(object o)=>o is int*[] pair; }")]
    [InlineData("class C { bool M(object o)=>o is (1+2); }")]
    [InlineData("class C { bool M(object o)=>o is nameof(C); }")]
    [InlineData("class C { bool M(object o)=>o is default(int); }")]
    [InlineData("class C { int M(object o){switch(o){case int x when x>0:return x;default:return 0;}} }")]
    [InlineData("class C { int M(object o){switch(o){case var x:return 1;}} }")]
    [InlineData("class C { int M(object o){switch(o){case 1 when o!=null:return 1;default:return 0;}} }")]
    [InlineData("class C { int M(object o){switch(o){case int @when:return @when;default:return 0;}} }")]
    [InlineData("class C { int M(object o, bool b){switch(o){case int x when b=true:return x;default:return 0;}} }")]
    [InlineData("class C { int M(object o){switch(o){case 1<2 when true:return 1;default:return 0;}} }")]
    public void Patterns_start_in_csharp7(string source)
    {
        using var prior = Parse(source, "CSharp6");
        using var current = Parse(source);
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { bool M(object o)=>o is int? x; }")]
    [InlineData("class C { bool M(object o)=>o is (int,int) pair; }")]
    [InlineData("class C { bool M(object o)=>o is (1,2); }")]
    [InlineData("class C { bool M(object o)=>o is not null; }")]
    [InlineData("class C { int M(object o){switch(o){case int when:return 1;}} }")]
    [InlineData("class C { int M(object o){switch(o){case (1,2):return 1;}} }")]
    [InlineData("class C { int M(object o, int y){switch(o){case 1=y when true:return 1;}} }")]
    [InlineData("class C { int M(object o, int y){switch(o){case (y=1) when true:return 1;}} }")]
    [InlineData("class C { bool M(object o)=>o is F(1); }")]
    [InlineData("class C { int M(object o){switch(o){case F(1) when true:return 1;}} }")]
    public void Later_and_malformed_patterns_are_rejected(string source)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("class C { bool M(object o)=>o is int ? true : false; }")]
    [InlineData("class C { bool M(object o)=>o is N.X; }")]
    [InlineData("class C { int M(int o){switch(o){case 1:return 1;default:return 0;}} }")]
    public void Historical_type_tests_and_switch_labels_still_parse(string source)
    {
        using var parsed = Parse(source);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void The_pattern_owns_its_shift_and_leaves_the_following_logical_operator()
    {
        const string source = "class C { const int N=1;bool M(object o)=>o is N<<2 && true; bool T(object o)=>o is C.N; }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int pattern = Assert.Single(nodes, n => IsConstantPatternExpressionExpression.Is(tree, n));
        var operand = IsConstantPatternExpressionExpression.Create(tree, pattern).Pattern;
        Assert.True(ShiftLeftExpressionExpression.Is(tree, operand.Index));
        int and = Assert.Single(nodes, n => AndExpressionExpression.Is(tree, n));
        Assert.Equal(pattern, AndExpressionExpression.Create(tree, and).Left.Index);
        Assert.Single(nodes, n => IsExpressionExpression.Is(tree, n));
    }

    [Fact]
    public void Named_multiplication_uses_a_constant_pattern_tree()
    {
        const string source = "class C { const int N=1,K=2;bool M(object o)=>o is N*K; }";
        using var parsed = Parse(source);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int pattern = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => IsConstantPatternExpressionExpression.Is(tree, n));
        Assert.True(MultiplyExpressionExpression.Is(tree, IsConstantPatternExpressionExpression.Create(tree, pattern).Pattern.Index));
    }

    [Fact]
    public void Declaration_and_guard_nodes_keep_their_own_source_spans()
    {
        const string source = "class C { int M(object o){switch(o){case int x when x>0:return x;case 0 when true:return 0;default:return -1;}} }";
        using var parsed = Parse(source);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int declaration = Assert.Single(nodes, n => DeclarationPatternNode.Is(tree, n));
        var pattern = DeclarationPatternNode.Create(tree, declaration);
        Assert.Equal("int", tree.GetText(pattern.Type.Index).ToString());
        Assert.Equal("x", tree.GetText(pattern.Designation.Index).ToString());
        Assert.Single(nodes, n => PatternSwitchLabelSwitchLabelExtension.Is(tree, n));
        int constant = Assert.Single(nodes, n => GuardedConstantSwitchLabelSwitchLabelExtension.Is(tree, n));
        var guard = GuardedConstantSwitchLabelSwitchLabelExtension.Create(tree, constant).Guard;
        Assert.Equal("true", tree.GetText(guard.Condition.Index).ToString());
        Assert.Equal(3, nodes.Count(n => SwitchLabelNode.Is(tree, n)));
    }

    [Fact]
    public void Pattern_grammar_can_be_selected_without_the_other_csharp7_modules()
    {
        const string source = "class C { bool M(object o){return o is int n;} }";
        var baseline = CSharp6Composition.CreateBuilder().Build();
        var withPatterns = CSharp6Composition.CreateBuilder().Add(PatternMatchingModule.Instance).Build();
        using var absent = baseline.Parse(source, CSharp6Composition.Start);
        using var present = withPatterns.Parse(source, CSharp6Composition.Start);
        Assert.False(absent.Success);
        Assert.True(present.Success && !present.HasErrors);
    }

    [Theory]
    [InlineData("class C { bool M(object o)=>o is default; }")]
    [InlineData("class C { int M(object o){switch(o){case default:return 1;}} }")]
    public void A_default_literal_is_rejected_as_a_pattern_operand(string source)
    {
        using var parsed = Parse(source, "CSharp7_3");
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2075");
    }

    private static ParseDocument Parse(string source, string profile = "CSharp7") =>
        CSharpParser.Parse(new(source, profile, "pattern.cs", []));
}
