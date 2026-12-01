using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp7RefReturnTests
{
    [Theory]
    [InlineData("class C { int x; ref int M(){return ref x;} }")]
    [InlineData("class C { static ref T M<T>(ref T x)=>ref x; }")]
    [InlineData("class C { int x; int M(){ref int L()=>ref x;return L();} }")]
    [InlineData("class C { int x; void M(){ref int y=ref x,z=ref x;y=z;} }")]
    [InlineData("class C { int x; delegate ref int D(); D M()=>()=>ref x; }")]
    [InlineData("class C { int x; delegate ref int D(); D M()=>delegate{return ref x;}; }")]
    [InlineData("class C { int x; ref int P{get{return ref x;}} ref int this[int i]=>ref x; }")]
    [InlineData("class C { int x; ref int P=>ref x; ref int this[int i]{get=>ref x;} }")]
    [InlineData("interface I { ref int M(); ref int P{get;} ref int this[int i]{get;} }")]
    [InlineData("class C { ref int M()=>throw new System.Exception(); }")]
    [InlineData("abstract class C { public abstract ref int P{get;} }")]
    [InlineData("class C { int x; int M(){ref int r=ref x;System.Collections.Generic.IEnumerable<int> L(){yield return 1;}return r;} }")]
    public void Ref_declarations_and_returns_start_in_csharp7(string source)
    {
        using var before = Parse(source, "CSharp6");
        using var after = Parse(source);
        Assert.False(before.Accepted);
        Assert.True(after.Accepted, string.Join(" | ", after.Issues));
    }

    [Theory]
    [InlineData("class C { int x; void M(){ref int y;} }")]
    [InlineData("class C { int x; void M(){ref int y=x;} }")]
    [InlineData("class C { int x; void M(){for(ref int y=ref x;;){break;}} }")]
    [InlineData("class C { int x; void M(){ref int y=ref x;y=ref x;} }")]
    [InlineData("class C { int x; ref readonly int M()=>ref x; }")]
    [InlineData("class C { int x; ref int M(bool b)=>ref (b?ref x:ref x); }")]
    [InlineData("class C { int x; void M(){if(true)ref int y=ref x;} }")]
    [InlineData("class C { object M()=>typeof(ref int); }")]
    [InlineData("class C { int x; ref void M()=>ref x; }")]
    [InlineData("class C { ref int M()=>ref throw new System.Exception(); }")]
    public void Csharp7_rejects_misplaced_and_later_ref_forms(string source)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("class C { int x; int M(){return ref x;} }")]
    [InlineData("class C { int x; int M()=>ref x; }")]
    [InlineData("class C { int x; ref int M(){return x;} }")]
    [InlineData("class C { int x; ref int P{get=>ref x;set{}} }")]
    [InlineData("class C { int x; async ref int M()=>ref x; }")]
    [InlineData("class C { int x; async Task M(){ref int y=ref x;} }")]
    [InlineData("class C { ref int P{get;} }")]
    [InlineData("class C { int x; System.Collections.Generic.IEnumerable<int> M(){ref int y=ref x;yield return y;} }")]
    public void Ref_return_and_local_restrictions_follow_the_nearest_owner(string source)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2072");
    }

    [Fact]
    public void Ref_return_and_local_declarations_have_typed_operands()
    {
        const string source = "class C { int x; ref int M(){ref int y=ref x;return ref y;} }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Single(nodes, node => RefLocalStatementStatement.Is(tree, node));
        int returned = Assert.Single(nodes, node => RefReturnStatementEmbeddedStatement.Is(tree, node));
        int declarator = Assert.Single(nodes, node => RefLocalDeclaratorNode.Is(tree, node));
        var local = RefLocalDeclaratorNode.Create(tree, declarator);
        Assert.Equal("x", tree.GetText(local.Initializer.Value.Index).ToString());
        Assert.Equal("y", tree.GetText(RefReturnStatementEmbeddedStatement.Create(tree, returned).Operand.Value.Index).ToString());
    }

    [Theory]
    [InlineData("CSharp6")]
    [InlineData("CSharp7")]
    public void Ref_prefixes_in_identifiers_and_ref_arguments_keep_their_meaning(string profile)
    {
        const string source = "class C { void M(ref int n){} int P(){int refValue=1;M(ref refValue);return refValue;} }";
        using var parsed = Parse(source, profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void Fused_returnref_is_a_type_name_in_a_local_declaration()
    {
        using var parsed = Parse("class C { ref int M(){returnref x;} }");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        Assert.DoesNotContain(Enumerable.Range(0, tree.NodeCount), node => RefReturnStatementEmbeddedStatement.Is(tree, node));
    }

    [Fact]
    public void Ref_returns_compose_without_the_local_function_module()
    {
        const string source = "class C { int x; ref int M()=>ref x; }";
        var baseline = CSharp6Composition.CreateBuilder().Build();
        var withRefs = CSharp6Composition.CreateBuilder().Add(RefReturnsModule.Instance).Build();
        using var before = baseline.Parse(source, CSharp6Composition.Start);
        using var after = withRefs.Parse(source, CSharp6Composition.Start);
        Assert.False(before.Success);
        Assert.True(after.Success && !after.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile = "CSharp7") =>
        CSharpParser.Parse(new(source, profile, "ref.cs", []));
}
