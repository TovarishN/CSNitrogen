using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp72RefConditionalTests
{
    [Theory]
    [InlineData("class C { int x,y;int M(bool b)=>b?ref x:ref y; }")]
    [InlineData("class C { int x,y;ref int M(bool b)=>ref b?ref x:ref y; }")]
    [InlineData("class C { int x,y;void M(bool b){ref int r=ref (b?ref x:ref y);r=0;} }")]
    [InlineData("class C { int x,y;void M(bool b){(b?ref x:ref y)=1;} }")]
    [InlineData("class C { int x,y,z;int M(bool a,bool b)=>a?ref x:ref b?ref y:ref z; }")]
    [InlineData("class C { int x,y,z;int M(bool a,bool b)=>a?ref b?ref x:ref y:ref z; }")]
    [InlineData("class C { int x,y;int M(bool a,bool b)=>a?1:b?ref x:ref y; }")]
    [InlineData("class C { int x,y;int M(object o)=>o is int?ref x:ref y; }")]
    [InlineData("class C { int x,y;void P(ref int v){} void M(bool b){P(ref b?ref x:ref y);} }")]
    [InlineData("class C { int x,y;string M(bool b)=>$\"{(b?ref x:ref y):D}\"; }")]
    public void Ref_conditionals_start_in_csharp72(string source)
    {
        using var prior = Parse(source, "CSharp7_1");
        using var current = Parse(source, "CSharp7_2");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { int x,y;int M(bool b)=>b?ref x:y; }")]
    [InlineData("class C { int x,y;int M(bool b)=>b?x:ref y; }")]
    [InlineData("class C { int x,y;int M(bool b)=>b?ref x:refy; }")]
    [InlineData("class C { int x,y;int M(bool b)=>b?ref throw new E():ref y; }")]
    [InlineData("class C { int x,y;int M(bool b)=>b?ref x:ref throw new E(); }")]
    [InlineData("class C { int x,y;string M(bool b)=>$\"{b?ref x:ref y}\"; }")]
    public void Mixed_unparenthesized_interpolation_and_throw_forms_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp7_2");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void The_ref_conditional_owns_its_right_nested_operand()
    {
        const string source = "class C { int x,y,z;int M(bool a,bool b)=>a?ref x:ref b?ref y:ref z; }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var conditionals = Enumerable.Range(0, tree.NodeCount)
            .Where(n => RefConditionalExpressionExpression.Is(tree, n)).ToArray();
        Assert.Equal(2, conditionals.Length);
        var outer = RefConditionalExpressionExpression.Create(tree, conditionals[0]);
        Assert.Equal("x", tree.GetText(outer.True.Value.Index).ToString());
        Assert.Equal(conditionals[1], outer.False.Value.Index);
    }

    [Fact]
    public void The_type_test_defers_the_question_mark_to_the_conditional()
    {
        using var parsed = Parse("class C { int x,y;int M(object o)=>o is int?ref x:ref y; }", "CSharp7_2");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => RefConditionalExpressionExpression.Is(tree, n));
        var conditional = RefConditionalExpressionExpression.Create(tree, node);
        var condition = IsExpressionExpression.Create(tree, conditional.Condition.Index);
        Assert.Equal("int", tree.GetText(condition.Type.Index).ToString());
        Assert.Equal("ref x", tree.GetText(conditional.True.Index).ToString());
    }

    [Fact]
    public void Ref_conditionals_are_selectable_without_readonly_references()
    {
        const string source = "class C { int x,y;int M(bool b)=>b?ref x:ref y; }";
        var baseline = CSharp7_1Composition.CreateBuilder().Build();
        var extended = CSharp7_1Composition.CreateBuilder().Add(RefConditionalsModule.Instance).Build();
        using var absent = baseline.Parse(source, CSharp7_1Composition.Start);
        using var present = extended.Parse(source, CSharp7_1Composition.Start);
        Assert.False(absent.Success);
        Assert.True(present.Success && !present.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "conditional.cs", []));
}
