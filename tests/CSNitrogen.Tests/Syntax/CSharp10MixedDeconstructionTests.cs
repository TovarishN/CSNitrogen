using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10MixedDeconstructionTests
{
    [Theory]
    [InlineData("(x,int y)=(1,2);")]
    [InlineData("(var y,x)=(1,2);")]
    [InlineData("(F,(a[0],int y))=(1,(2,3));")]
    [InlineData("((int y,F),x)=((1,2),3);")]
    [InlineData("(x,var (y,z))=(1,(2,3));")]
    [InlineData("(x,(x),int z)=(1,2,3);")]
    [InlineData("for (G(), (x,int y)=(1,2);false;) {}")]
    [InlineData("for ((x,int y)=(1,2), G();false;) {}")]
    [InlineData("if (true) (x,int y)=(1,2);")]
    [InlineData("(R(),int y)=(1,2);")]
    [InlineData("(var(x,F)[0],int y)=(1,2);")]
    public void Mixed_deconstruction_starts_in_csharp10(string statement)
    {
        using var prior = Parse(statement, "CSharp9");
        Assert.False(prior.Accepted);
        using var current = Parse(statement, "CSharp10");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("foreach ((x,int y) in new[]{(1,2)}) {}")]
    [InlineData("for (;false;(x,int y)=(1,2)) {}")]
    [InlineData("var z = ((x,int y)=(1,2));")]
    [InlineData("return (x,int y)=(1,2);")]
    [InlineData("((x,int y))=(1,2);")]
    [InlineData("(x,(int y))=(1,2);")]
    [InlineData("(x,int y)+=(1,2);")]
    [InlineData("(a:x,int y)=(1,2);")]
    [InlineData("((a:x,b:F),int y)=((1,2),3);")]
    [InlineData("(((x,F)),int y)=((1,2),3);")]
    public void Invalid_mixed_deconstruction_reports_diagnostics(string statement)
    {
        using var parsed = Parse(statement, "CSharp10");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_typed_tree_retains_declarations_and_assignment_targets()
    {
        using var parsed = Parse("(F,(a[0],int y))=(1,(2,3));", "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int target = Assert.Single(nodes, n => MixedDeclarationTargetDeclarationTargetExtension.Is(tree, n));
        var tuple = MixedDeclarationTargetDeclarationTargetExtension.Create(tree, target).Tuple;
        Assert.Equal(2, tuple.Items.Count);
        Assert.Equal("(F,(a[0],int y))", tree.GetText(tuple.Index).ToString());
        string[] assigned = nodes.Where(n => MixedAssignmentElementNode.Is(tree, n))
            .Select(n => tree.GetText(MixedAssignmentElementNode.Create(tree, n).Value.Index).ToString()).ToArray();
        Assert.Equal(new[] { "F", "a[0]" }, assigned);
        int declaration = Assert.Single(nodes, n => DeconstructionVariableNode.Is(tree, n));
        Assert.Equal("int y", tree.GetText(declaration).ToString());
    }

    [Theory]
    [InlineData("(int y,int z)=(1,2);")]
    [InlineData("(_,int y)=(1,2);")]
    [InlineData("(x,F)=(1,2);")]
    public void Pure_declarations_and_assignments_keep_their_trees(string statement)
    {
        using var parsed = Parse(statement, "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.DoesNotContain(Enumerable.Range(0, parsed.Tree.NodeCount), n => MixedDeconstructionTupleNode.Is(parsed.Tree, n));
    }

    [Fact]
    public void Mixed_deconstruction_composes_over_csharp7()
    {
        const string source = "class C { void M() { int x=0; (x,int y)=(1,2); } }";
        var builder = CSharp7Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp7Composition.Start);
        using var current = builder.Add(MixedDeconstructionModule.Instance).Build().Parse(source, CSharp7Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp10").Profile);
        Assert.Contains("csharp10.mixed-deconstruction", profile.Features);
        Assert.DoesNotContain("csharp-10.0.mixed-deconstructions", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string statement, string profile) =>
        CSharpParser.Parse(new($"class C {{ int F; int G()=>0; ref int R()=>ref F; int[] var(int a,int b)=>new int[5]; object M() {{ int x=0; int[] a=new int[1]; {statement} return null; }} }}",
            profile, "mixed-deconstruction.cs", []));
}
