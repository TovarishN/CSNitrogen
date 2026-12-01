using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp7TupleTests
{
    [Theory]
    [InlineData("class C { (int left,string right) M()=>(left:1,right:\"r\"); }")]
    [InlineData("class C { G<(int,(string,int))> F; }")]
    [InlineData("class C { int M()=>(1,2).Item2; }")]
    [InlineData("class C { object M(object value)=>((int,string))value; }")]
    [InlineData("class C { object M(object value)=>((int,string)[])value; }")]
    [InlineData("class C { object M(object value)=>((int,string)?)value; }")]
    [InlineData("class C { (int,string)? P; object M()=>new (int,string)[1]; }")]
    [InlineData("class C { object M()=>new (int,string)[]{(1,\"a\")}; }")]
    [InlineData("class C { void M(){int x=0,y=0;(x,y)=(1,2);} }")]
    [InlineData("class C { void M()=>Use(out (int,string) pair); }")]
    [InlineData("class C { object M(bool b)=>(b?1:2, second:3); }")]
    [InlineData("class C { bool M(object o)=>o is (int,int)[] ? true : false; }")]
    [InlineData("class C { object M(object o)=>o as (int,int)? ?? (1,2); }")]
    [InlineData("class C : I<(int,int)>{}")]
    [InlineData("class C { object M(int x)=>((int,int))$\"{x}\"; }")]
    [InlineData("class C { object M(int x)=>((int,int))$@\"{x}\"; }")]
    public void Tuple_types_and_expressions_start_in_csharp7(string source)
    {
        using var prior = Parse(source, "CSharp6");
        using var current = Parse(source, "CSharp7");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { (int) M()=>1; }")]
    [InlineData("class C { object M()=>(name:1); }")]
    [InlineData("class C { object M()=>(1,2,); }")]
    [InlineData("class C { object M()=>(1,); }")]
    [InlineData("class C { object M()=>new (int,string)(1,\"a\"); }")]
    [InlineData("class C { object M()=>new (int,int){Item1=1}; }")]
    [InlineData("class C { object M(int x)=>((int,int))-x; }")]
    [InlineData("class C { bool M(object o)=>o is (int,int); }")]
    [InlineData("class C { bool M(object o)=>o is (int,int) ? true : false; }")]
    [InlineData("class C { bool M(object o)=>o is (int,int)?[]; }")]
    [InlineData("class C : (int,int) {}")]
    public void Misplaced_and_incomplete_tuple_forms_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp7");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void Tuple_cast_lambda_and_addition_keep_their_own_trees()
    {
        const string source = "class C { object M(object o)=>((int,int))o; object L()=>(a,b)=>a; object N()=>((a,b))+c; }";
        using var parsed = Parse(source, "CSharp7");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Single(nodes, node => CastExpressionExpression.Is(tree, node));
        Assert.Single(nodes, node => LambdaExpressionExpression.Is(tree, node));
        Assert.Single(nodes, node => AddExpressionExpression.Is(tree, node));
    }

    [Fact]
    public void Tuple_type_and_literal_names_are_explicit_and_ordered()
    {
        const string source = "class C { (int left,string right) M() => (left:1,right:\"r\"); }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        var types = nodes.Where(n => TupleTypeElementNode.Is(tree, n)).Select(n => TupleTypeElementNode.Create(tree, n)).ToArray();
        var elements = nodes.Where(n => TupleElementNode.Is(tree, n)).Select(n => TupleElementNode.Create(tree, n)).ToArray();
        Assert.Equal(new[] { "left", "right" }, types.Select(t => tree.GetText(t.Name.Value.Index).ToString()));
        Assert.Equal(new[] { "left", "right" }, elements.Select(e => tree.GetText(e.Name.Value.Name.Index).ToString()));
        Assert.Equal(new[] { "int", "string" }, types.Select(t => tree.GetText(t.Type.Index).ToString()));
        Assert.Equal(new[] { "1", "\"r\"" }, elements.Select(e => tree.GetText(e.Value.Index).ToString()));
    }

    [Fact]
    public void Nullable_tuples_require_the_nullable_tuple_module()
    {
        const string tuple = "class C { (int,int) M(){return (1,2);} }";
        const string nullable = "class C { (int,int)? P; }";
        var baseline = CSharp2Composition.CreateBuilder().Add(TuplesModule.Instance).Build();
        var extended = CSharp2Composition.CreateBuilder().Add(TuplesModule.Instance).Add(NullableTuplesModule.Instance).Build();
        using var plain = baseline.Parse(tuple, CSharp2Composition.Start);
        using var prior = baseline.Parse(nullable, CSharp2Composition.Start);
        using var current = extended.Parse(nullable, CSharp2Composition.Start);
        Assert.True(plain.Success && !plain.HasErrors);
        Assert.False(prior.Success);
        Assert.True(current.Success && !current.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "tuple.cs", []));
}
