using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp7DeconstructionTests
{
    [Theory]
    [InlineData("class C { void M(){var (x,y)=(1,2);} }")]
    [InlineData("class C { void M(){var (x,y)=Pair();} }")]
    [InlineData("class C { void M(){var (x,(y,_))=(1,(2,3));} }")]
    [InlineData("class C { void M(){(int x,(int y,int z))=(1,(2,3));} }")]
    [InlineData("class C { void M(){(int x,var (y,z))=(1,(2,3));} }")]
    [InlineData("class C { void M(){((int,int) x,int y)=((1,2),3);} }")]
    [InlineData("class C { void M(){((_,_),int y)=((1,2),3);} }")]
    [InlineData("class C { void M(){if(true) var (x,y)=(1,2);} }")]
    [InlineData("class C { void M(){for(var (x,y)=(1,2), F();x<2;x++){} } }")]
    [InlineData("class C { void M(){for(F(),var (x,y)=(1,2);x<2;x++){} } }")]
    [InlineData("class C { void M(){for(F(),var (x,y)=Pair();x<2;x++){} } }")]
    [InlineData("class C { void M(){foreach(var (x,y) in new[]{(1,2)}){} } }")]
    [InlineData("class C { void M(){foreach((int x,int y) in new[]{(1,2)}){} } }")]
    [InlineData("class C { void M(){foreach((_,_) in new[]{(1,2)}){} } }")]
    public void Declaration_and_foreach_deconstruction_start_in_csharp7(string source)
    {
        using var prior = Parse(source, "CSharp6");
        using var current = Parse(source);
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { object M()=>(var (a,b)=(1,2)); }")]
    [InlineData("class C { object M()=>((int a,int b)=(1,2)); }")]
    [InlineData("class C { void M(){for(int i=0;i<1;var (a,b)=(1,2))i++;} }")]
    [InlineData("class C { void M(){var (a,b)+=(1,2);} }")]
    [InlineData("class C { void M(){var((a),b)=3;} }")]
    [InlineData("class C { void M(){var(1,2)=3;} }")]
    [InlineData("class C { void M(){var()=3;} }")]
    [InlineData("class C { void M(){int x=0;(x,int y)=(1,2);} }")]
    [InlineData("class C { void M(){int x=0;(x,var (y,z))=(1,(2,3));} }")]
    [InlineData("class C { void M(){int x=0,y=0;(a:x,b:y)=(1,2);} }")]
    [InlineData("class C { void M(){int x=0,y=0;((x,y))=(1,2);} }")]
    [InlineData("class C { void M(){int x=0,y=0,z=0;(((x,y)),z)=((1,2),3);} }")]
    [InlineData("class C { void M(){foreach((x,y) in new[]{(1,2)}){} } }")]
    public void Declaration_placement_and_tuple_assignment_targets_are_checked(string source)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("class C { int x; ref int @var(int a,int b)=>ref x; void M(){@var(1,2)=3;} }")]
    [InlineData("class C { int x; ref int var(int a,int b)=>ref x; void M(){int a=0,b=0;(var(a,b))=3;} }")]
    [InlineData("class C { int x; ref int var(int a)=>ref x; void M(){int a=0,b=0;(var((a)),b)=(3,4);} }")]
    [InlineData("class C { int x; ref int var(int a,int b)=>ref x; void M(){this.var(1,2)=3;} }")]
    [InlineData("class C { void M(){var(x,y);foreach(var x in new[]{1}){} } }")]
    [InlineData("class C { void M(){int x=0,y=0;(x,(y))=(1,2);} }")]
    public void Ordinary_expression_and_foreach_forms_keep_their_trees(string source)
    {
        using var parsed = Parse(source);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void The_declaration_for_initializer_and_foreach_have_typed_targets()
    {
        const string source = "class C { void M(){var (x,(y,_))=(1,(2,3));for(var (a,b)=(1,2);a<b;a++){} foreach((int p,int q) in xs){} } }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int statement = Assert.Single(nodes,
            n => DeconstructionDeclarationStatementEmbeddedStatementExtension.Is(tree, n));
        var declaration = DeconstructionDeclarationStatementEmbeddedStatementExtension.Create(tree, statement).Declaration;
        var target = ImplicitDeconstructionNode.Create(tree, declaration.Target.Index);
        Assert.Equal(2, target.Designation.Items.Count);
        Assert.Equal("(x,(y,_))", tree.GetText(target.Designation.Index).ToString());
        Assert.Single(nodes, n => DeconstructionForInitializerForInitializerExtension.Is(tree, n));
        int loop = Assert.Single(nodes, n => DeconstructingForeachStatementEmbeddedStatementExtension.Is(tree, n));
        var foreachTarget = DeconstructingForeachStatementEmbeddedStatementExtension.Create(tree, loop).Target;
        Assert.Equal("(int p,int q)", tree.GetText(foreachTarget.Index).ToString());
    }

    [Fact]
    public void Typed_deconstruction_is_selectable_with_the_tuple_module()
    {
        const string source = "class C { void M(){(int x,int y)=(1,2);} }";
        var tuples = CSharp6Composition.CreateBuilder().Add(TuplesModule.Instance).Build();
        var deconstruction = CSharp6Composition.CreateBuilder().Add(TuplesModule.Instance).Add(DeconstructionModule.Instance).Build();
        using var absent = tuples.Parse(source, CSharp6Composition.Start);
        using var present = deconstruction.Parse(source, CSharp6Composition.Start);
        Assert.False(absent.Success);
        Assert.True(present.Success && !present.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile = "CSharp7") =>
        CSharpParser.Parse(new(source, profile, "deconstruction.cs", []));
}
