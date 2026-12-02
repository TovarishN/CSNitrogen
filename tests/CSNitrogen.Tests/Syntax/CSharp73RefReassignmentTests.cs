using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp73RefReassignmentTests
{
    [Theory]
    [InlineData("class C { int x,y; void M(){ref int r=ref x;r=ref y;} }")]
    [InlineData("class C { int x,y; void M(){ref readonly int r=ref x;r=ref y;} }")]
    [InlineData("class C { int x; void M(ref int r){r=ref x;} void N(in int r){r=ref x;} }")]
    [InlineData("class C { int x; void M(out int r){r=0;r=ref x;} }")]
    [InlineData("class C { int x,y; void M(){ref int r=ref x;ref int s=ref x;r=ref s=ref y;} }")]
    [InlineData("class C { int x,y; void M(){ref int r=ref x;int a;a=r=ref y;} }")]
    [InlineData("class C { int x; ref int M(ref int r)=>ref (r=ref x); }")]
    [InlineData("class C { int x,y; void M(bool b){ref int r=ref x;r=ref b?ref x:ref y;} }")]
    [InlineData("class C { int x,y; void M(){for(ref int r=ref x,s=ref y;r<1;r=ref s){break;}} }")]
    [InlineData("class C { int x,y; void M(){for(ref readonly int r=ref x;r<1;r=ref y){break;}} }")]
    [InlineData("class C { int x,y; void M(){ref int r=ref x;for(r=ref y;r<1;r=ref x){break;}} }")]
    public void Ref_assignments_and_for_declarations_start_in_csharp73(string source)
    {
        using var prior = Parse(source, "CSharp7_2");
        using var current = Parse(source);
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { void M(){r+=ref x;} }")]
    [InlineData("class C { void M(){r=ref throw new E();} }")]
    [InlineData("class C { void M(){(r,s)=ref x;} }")]
    [InlineData("class C { void M(){a+b=ref x;} }")]
    [InlineData("class C { void M(){for(ref int r=x;;){break;}} }")]
    [InlineData("class C { void M(){for(ref int r;;){break;}} }")]
    public void Ref_assignment_and_declaration_require_the_expected_shapes(string source)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("class C { C M()=>new C{this.r=ref x}; }", "CSN2030")]
    [InlineData("class C { int M(int i){switch(i){case (r=ref x):return 1;default:return 0;}} }", "CSN2075")]
    [InlineData("class C { [A(C.r=ref C.x)] void M(){} }", "CSN2006")]
    public void Ref_assignment_obeys_existing_non_assignment_contexts(string source, string code)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == code);
    }

    [Theory]
    [InlineData("async Task M(){for(ref int r=ref x;;){int n=r;await F();break;}}")]
    [InlineData("System.Collections.Generic.IEnumerable<int> M(){for(ref readonly int r=ref x;;){yield return r;break;}}")]
    public void For_ref_locals_follow_the_same_async_and_iterator_boundary(string member)
    {
        string source = "class C { int x; " + member + " }";
        using var prior = Parse(source);
        using var later = Parse(source, "CSharp13");
        Assert.Contains(prior.Issues, issue => issue.Code == "CSN2072");
        Assert.True(later.Accepted, string.Join(" | ", later.Issues));
    }

    [Fact]
    public void Ref_assignments_nest_to_the_right_and_leave_the_value_assignment_view()
    {
        const string source = "class C { void M(){a=r=ref s=ref y;} }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int value = Assert.Single(nodes, n => AssignmentExpressionExpression.Is(tree, n));
        var outer = RefAssignmentExpressionExpression.Create(tree, AssignmentExpressionExpression.Create(tree, value).Value.Index);
        var inner = RefAssignmentExpressionExpression.Create(tree, outer.Operand.Value.Index);
        Assert.Equal("r", tree.GetText(outer.Target.Index).ToString());
        Assert.Equal("s", tree.GetText(inner.Target.Index).ToString());
        Assert.Equal("ref y", tree.GetText(inner.Operand.Index).ToString());
    }

    [Fact]
    public void A_for_ref_declaration_has_a_typed_modifier_and_declarators()
    {
        using var parsed = Parse("class C { void M(){for(ref readonly int r=ref x,s=ref y;;){break;}} }");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => RefForInitializerForInitializerExtension.Is(tree, n));
        var initializer = RefForInitializerForInitializerExtension.Create(tree, node);
        Assert.True(ReadonlyRefModifierReferenceModifier.Is(tree, initializer.Ref.Index));
        Assert.Equal(2, initializer.Locals.Count);
        Assert.Equal("y", tree.GetText(initializer.Locals[1].Initializer.Value.Index).ToString());
    }

    [Fact]
    public void Ref_reassignment_can_be_selected_without_ref_conditionals()
    {
        const string source = "class C { void M(ref int r){r=ref x;} }";
        var baseline = CSharp7Composition.CreateBuilder().Build();
        var extended = CSharp7Composition.CreateBuilder().Add(RefReassignmentModule.Instance).Build();
        using var absent = baseline.Parse(source, CSharp7Composition.Start);
        using var present = extended.Parse(source, CSharp7Composition.Start);
        Assert.False(absent.Success);
        Assert.True(present.Success && !present.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile = "CSharp7_3") =>
        CSharpParser.Parse(new(source, profile, "reassignment.cs", []));
}
