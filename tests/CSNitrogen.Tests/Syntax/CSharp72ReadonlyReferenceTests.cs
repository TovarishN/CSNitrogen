using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp72ReadonlyReferenceTests
{
    [Theory]
    [InlineData("class C { int x; void P(in int n=1){} void M(){P();P(in x);P(n:in x);} }")]
    [InlineData("class C { delegate int D(in int y); D M()=>(in int y)=>y; D N()=>delegate(in int y){return y;}; }")]
    [InlineData("class C { int x; void M(){int L(in int a)=>a;L(in x);} }")]
    [InlineData("class C { public static C operator +(in C x,in C y)=>x; }")]
    [InlineData("class C { public static implicit operator int(in C x=null)=>0; }")]
    [InlineData("static class S { public static void P(this ref int x){} public static void Q(ref this int x){} }")]
    [InlineData("static class S { public static void P(this in int x){} public static void Q(in this int x){} }")]
    [InlineData("class C { int this[in int x]=>x; int M(int i)=>this[in i]; }")]
    [InlineData("class C { int this[in int x]{get{System.Collections.Generic.IEnumerable<int> L(){yield return 1;}return x;}} }")]
    [InlineData("class B { public int this[in int x]=>x; } class C:B { int M(int i)=>base[in i]; }")]
    [InlineData("class C { int this[in int x,int y]=>x; object M(C c,int i)=>c?[x:in i,1]; }")]
    [InlineData("class C { int x; ref readonly int M(){ref readonly int y=ref x;return ref y;} }")]
    [InlineData("class C { int x; ref readonly int P{get=>ref x;} ref readonly int this[int i]=>ref x; }")]
    [InlineData("class C { int x; delegate ref readonly int D(); D M()=>()=>ref x; }")]
    [InlineData("class C { int x; int M(){ref readonly int L()=>ref x;return L();} }")]
    public void Readonly_reference_forms_start_in_csharp72(string source)
    {
        using var prior = Parse(source, "CSharp7_1");
        using var current = Parse(source);
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("static class S { public static void P(in this int x=1){} }", "CSN2032")]
    [InlineData("static class S { public static void P(this in this int x){} }", "CSN2032")]
    [InlineData("class C { int this[ref int x]=>x; }", "CSN2010")]
    [InlineData("class C { async Task M(in int x){await F();} }", "CSN2052")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M(in int x){yield return x;} }", "CSN2072")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> this[in int x]{get{yield return x;}} }", "CSN2072")]
    [InlineData("class C { async Task M(){ref readonly int y=ref x;await F();} }", "CSN2072")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M(){ref readonly int y=ref x;yield return y;} }", "CSN2072")]
    [InlineData("class C { ref readonly int P {get=>ref x;set{}} }", "CSN2072")]
    public void Readonly_reference_restrictions_use_the_nearest_declaration(string source, string code)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == code);
    }

    [Theory]
    [InlineData("class C { void M(){ref readonly int y=x;} }")]
    [InlineData("class C { void M(){readonly ref int y=ref x;} }")]
    [InlineData("class C { ref readonly void M()=>ref x; }")]
    [InlineData("class C { int this[in int x,int y]=>x; int M(int i,int j)=>this[in i,ref j]; }")]
    [InlineData("class C { int this[in int x,int y]=>x; int M(int i)=>this[in i,y:out var j]; }")]
    public void Readonly_declarations_require_ref_order_type_and_initializer(string source)
    {
        using var parsed = Parse(source);
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void Reversed_receivers_and_readonly_locals_have_distinct_typed_nodes()
    {
        const string source = "static class S { static void P(in this int x){} static ref readonly int M(){ref readonly int y=ref x;return ref y;} }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int receiver = Assert.Single(nodes, n => InThisParameterPostModeReceiver.Is(tree, n));
        var mode = InThisParameterPostModeReceiver.Create(tree, receiver);
        Assert.Equal("in", tree.GetText(mode.Keyword.Index).ToString());
        Assert.Equal("this", tree.GetText(mode.Receiver.Index).ToString());
        Assert.Single(nodes, n => ReadonlyRefModifierReferenceModifier.Is(tree, n));
        Assert.Single(nodes, n => ReadonlyRefLocalStatementStatement.Is(tree, n));
    }

    [Fact]
    public void Input_parameters_and_readonly_references_can_be_composed_independently()
    {
        const string input = "class C { void P(in int n){} }";
        const string readOnly = "class C { ref readonly int M()=>ref x; }";
        var inputs = CSharp7_1Composition.CreateBuilder().Add(InParametersModule.Instance).Build();
        var references = CSharp7_1Composition.CreateBuilder().Add(ReadonlyReferencesModule.Instance).Build();
        using var inputAccepted = inputs.Parse(input, CSharp7_1Composition.Start);
        using var inputOmitted = references.Parse(input, CSharp7_1Composition.Start);
        using var referenceAccepted = references.Parse(readOnly, CSharp7_1Composition.Start);
        using var referenceOmitted = inputs.Parse(readOnly, CSharp7_1Composition.Start);
        Assert.True(inputAccepted.Success && !inputAccepted.HasErrors);
        Assert.False(inputOmitted.Success);
        Assert.True(referenceAccepted.Success && !referenceAccepted.HasErrors);
        Assert.False(referenceOmitted.Success);
    }

    [Theory]
    [InlineData("async Task M(){ref readonly int y=ref x;int copy=y;await F();}")]
    [InlineData("System.Collections.Generic.IEnumerable<int> M(){ref readonly int y=ref x;yield return y;}")]
    public void Earlier_input_parameters_do_not_disable_csharp13_ref_locals(string member)
    {
        string source = "class C { int x; void Input(in int n){} " + member + " }";
        using var prior = Parse(source, "CSharp12");
        using var enabled = Parse(source, "CSharp13");
        Assert.False(prior.Accepted);
        Assert.True(enabled.Accepted, string.Join(" | ", enabled.Issues));
    }

    private static ParseDocument Parse(string source, string profile = "CSharp7_2") =>
        CSharpParser.Parse(new(source, profile, "readonly.cs", []));
}
