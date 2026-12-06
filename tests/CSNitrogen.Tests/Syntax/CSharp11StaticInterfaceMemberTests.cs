using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11StaticInterfaceMemberTests
{
    [Theory]
    [InlineData("interface I { static abstract void M(); }")]
    [InlineData("interface I { private protected static abstract void M(); }")]
    [InlineData("interface I { static virtual void M() {} }")]
    [InlineData("interface I { static extern virtual void M(); }")]
    [InlineData("interface I { private static sealed void M() {} }")]
    [InlineData("interface I { static abstract int P { get; protected set; } }")]
    [InlineData("interface I { static virtual int P { get; private set; } = 1; }")]
    [InlineData("interface I { static virtual int P { get=>1; private set {} } }")]
    [InlineData("interface I { static sealed int P => 1; }")]
    [InlineData("interface I { static abstract event System.Action A, B; }")]
    [InlineData("interface I { static virtual event System.Action E; }")]
    [InlineData("interface I { static virtual event System.Action E { add {} remove {} } }")]
    [InlineData("interface I { private static sealed event System.Action E; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y); }")]
    [InlineData("interface I { static sealed I operator +(I x,I y)=>x; }")]
    [InlineData("interface I { static I operator +(I x,I y)=>x; static sealed I operator checked +(I x,I y)=>x; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract bool operator ==(T x,T y); static abstract bool operator !=(T x,T y); }")]
    [InlineData("interface I<T> where T:I<T> { static abstract explicit operator int(T x); static abstract implicit operator T(int x); }")]
    [InlineData("interface I<T> where T:I<T> { static extern virtual explicit operator int(T x); }")]
    [InlineData("interface I<T> where T:I<T> { static abstract explicit operator int(T x); static abstract explicit operator checked int(T x); }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y); static abstract T operator checked +(T x,T y); }")]
    [InlineData("interface I { static abstract void M(); } class C:I { static void I.M() {} }")]
    [InlineData("interface I { static abstract void M(); } interface J:I { static void I.M() {} }")]
    [InlineData("interface I { static virtual void M() {} } interface J:I { static abstract void I.M(); }")]
    [InlineData("interface I { static abstract void M(); } class C:I { static extern void I.M(); }")]
    [InlineData("interface I { static abstract int P {get;set;} } class C:I { static int I.P {get;set;} }")]
    [InlineData("interface I { static abstract int P {get;set;} } interface J:I { static int I.P {get;set;} = 1; }")]
    [InlineData("interface I { static abstract event System.Action E; } class C:I { static event System.Action I.E {add{} remove{}} }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y); } struct S:I<S> { static S I<S>.operator +(S x,S y)=>x; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y); } interface J<T>:I<T> where T:J<T> { static T I<T>.operator +(T x,T y)=>x; }")]
    [InlineData("interface I<T> where T:I<T> { static virtual T operator +(T x,T y)=>x; } interface J<T>:I<T> where T:J<T> { static abstract T I<T>.operator +(T x,T y); }")]
    [InlineData("interface I<T> where T:I<T> { static abstract explicit operator int(T x); } struct S:I<S> { static extern explicit I<S>.operator int(S x); }")]
    [InlineData("interface I<T> where T:I<T> { static abstract explicit operator int(T x); } interface J<T>:I<T> where T:J<T> { static explicit I<T>.operator int(T x)=>0; }")]
    [InlineData("interface I<T> where T:I<T> { static virtual explicit operator int(T x)=>0; } interface J<T>:I<T> where T:J<T> { static abstract explicit I<T>.operator int(T x); }")]
    [InlineData("class C:I { static void I.M() {} static int I.P { get; set; } static event System.Action I.E {add{} remove{}} }")]
    [InlineData("interface I<T> where T:I<T> { static abstract System.Collections.Generic.IEnumerable<int> operator +(T x,T y); } struct S:I<S> { static System.Collections.Generic.IEnumerable<int> I<S>.operator +(S x,S y) { yield return 1; } }")]
    [InlineData("interface I { static virtual event System.Action E; } interface J:I { static abstract event System.Action I.E; }")]
    [InlineData("interface I<T> where T:I<T> { static virtual event System.Action E; } interface J<T>:I<T> where T:J<T> { static abstract event System.Action I<T>.E; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y=default); static abstract explicit operator int(T x=default); }")]
    public void Static_interface_contracts_and_implementations_start_at_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("interface I { private static abstract void M(); }")]
    [InlineData("interface I { static abstract void M() {} }")]
    [InlineData("interface I { static virtual void M(); }")]
    [InlineData("interface I { static sealed int F = 1; }")]
    [InlineData("interface I { static abstract int F; }")]
    [InlineData("interface I { static extern abstract void M(); }")]
    [InlineData("interface I { static abstract int P { private get; set; } }")]
    [InlineData("interface I { static abstract int P { get; init; } }")]
    [InlineData("interface I { static abstract int P { get; set; } = 1; }")]
    [InlineData("interface I { static abstract event System.Action E = null; }")]
    [InlineData("interface I { static abstract event System.Action E { add; remove; } }")]
    [InlineData("interface I<T> where T:I<T> { static bool operator ==(T x,T y)=>true; static bool operator !=(T x,T y)=>false; }")]
    [InlineData("interface I<T> where T:I<T> { protected static abstract T operator +(T x,T y); }")]
    [InlineData("interface I<T> where T:I<T> { new static abstract T operator +(T x,T y); }")]
    [InlineData("interface I<T> where T:I<T> { static explicit operator int(T x)=>0; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator ++(T x,T y); }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(ref T x,T y); }")]
    [InlineData("interface I { static abstract int this[int x] {get;} }")]
    [InlineData("interface I { static abstract void M(); } interface J:I { static sealed void I.M() {} }")]
    [InlineData("interface I { static abstract void M(); } abstract class C:I { static abstract void I.M(); }")]
    [InlineData("interface I { static abstract void M(); } class C:I { public static void I.M() {} }")]
    [InlineData("interface I { static abstract void M(); } class C:I { static void I.M(); }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y); } struct S:I<S> { S I<S>.operator +(S x,S y)=>x; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y); } struct S:I<S> { public static S I<S>.operator +(S x,S y)=>x; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y); } struct S:I<S> { static S I<S>.operator +(ref S x,S y)=>x; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract explicit operator int(T x); } struct S:I<S> { static explicit I<S>.operator int(S x,S y)=>0; }")]
    [InlineData("interface I { static abstract event System.Action E; } interface J:I { static event System.Action I.E; }")]
    [InlineData("interface I { static abstract event System.Action E; } class C:I { static extern event System.Action I.E; }")]
    [InlineData("interface I { static virtual event System.Action E; } interface J:I { public static abstract event System.Action I.E; }")]
    [InlineData("interface I { int this[int i] {get;} } class C:I { static int I.this[int i] => 0; }")]
    [InlineData("interface I { int this[int i] {get;} } class C:I { static int I.this[int i] { get => 0; } }")]
    public void Invalid_static_interface_member_forms_are_rejected(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.False(document.Accepted);
    }

    [Fact]
    public void Qualified_checked_and_unchecked_operators_keep_distinct_nodes()
    {
        const string source = """
            namespace N {
                public interface I<T> where T:I<T>
                {
                    static abstract T operator +(T x,T y);
                    static abstract T operator checked +(T x,T y);
                    static abstract explicit operator int(T x);
                    static abstract explicit operator checked int(T x);
                }
            }
            struct S : N.I<S>
            {
                static S global::N.I<S>.operator +(S x,S y)=>x;
                static S N.I<S>.operator checked +(S x,S y)=>x;
                static explicit N.I<S>.operator int(S x)=>0;
                static explicit N.I<S>.operator checked int(S x)=>0;
            }
            """;
        using var document = Parse(source, "CSharp14");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var kinds = Enumerable.Range(0, tree.NodeCount)
            .Select(n => tree.Language!.GetKindName(tree.Kind(n))).ToArray();
        foreach (string kind in new[] { "OperatorDeclaration", "CheckedOperatorDeclaration", "ConversionDeclaration",
            "CheckedConversionDeclaration", "ExplicitInterfaceOperatorDeclaration", "ExplicitInterfaceCheckedOperatorDeclaration",
            "ExplicitInterfaceConversionDeclaration", "ExplicitInterfaceCheckedConversionDeclaration" })
            Assert.Single(kinds, candidate => candidate == kind);
        int explicitOperator = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => ExplicitInterfaceOperatorDeclarationNode.Is(tree, node));
        var op = ExplicitInterfaceOperatorDeclarationNode.Create(tree, explicitOperator);
        Assert.Equal("global::", tree.GetText(op.Interface.Prefix.Value.Index).ToString());
        Assert.Equal("N.I", tree.GetText(op.Interface.Name.Index).ToString());
        Assert.Equal("+", tree.GetText(op.Operator.Index).ToString());
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.Contains("csharp11.static-interface-members", profile.Features);
        Assert.DoesNotContain("csharp-11.0.static-abstract-members-in-interfaces", profile.MissingFeatures);
    }

    [Fact]
    public void Qualified_operator_syntax_can_be_composed_with_checked_operators()
    {
        const string source = "struct S:I<S> { static S I<S>.operator checked +(S x,S y)=>x; }";
        var builder = CSharp10Composition.CreateBuilder().Add(CheckedOperatorsModule.Instance);
        using var before = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!before.Success || before.HasErrors);
        using var current = builder.Add(StaticInterfaceMembersModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(current.Success && !current.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "static-interface-members.cs", []));
}
