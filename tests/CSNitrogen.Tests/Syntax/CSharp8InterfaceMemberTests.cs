using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8InterfaceMemberTests
{
    [Theory]
    [InlineData("interface I { int M() { return 0; } }")]
    [InlineData("interface I { public abstract int P { get; } protected abstract void M(); }")]
    [InlineData("interface I { int M() => Helper(); private static int Helper() => 0; }")]
    [InlineData("interface I { static async System.Threading.Tasks.Task M() { await System.Threading.Tasks.Task.Yield(); } }")]
    [InlineData("interface I { int P { get => 0; private set {} } int this[int i] => i; }")]
    [InlineData("interface I { static int P { get; set; } = 3; static int x = 1; const int N = 2; }")]
    [InlineData("interface I { event System.Action E { add {} remove {} } }")]
    [InlineData("interface I { static event System.Action E = delegate {}; }")]
    [InlineData("interface I { static I() {} static int operator +(I a, I b) => 1; }")]
    [InlineData("interface I { static int operator -(I a) => 1; }")]
    [InlineData("interface I { public int P { set; } public int Q { get; protected set; } }")]
    [InlineData("partial interface I { partial void M(); static partial void N(); }")]
    [InlineData("interface I { int P { get; private protected set; } }")]
    [InlineData("interface I { extern int P { get; private set; } virtual extern void M(); }")]
    [InlineData("interface I<out T> { interface J {} delegate T D(); }")]
    [InlineData("interface I { class C {} struct S {} interface J {} enum E { A } delegate void D(); }")]
    [InlineData("interface B { void M() {} } interface D : B { void B.M() {} }")]
    [InlineData("interface B { void M() {} } interface D : B { abstract void B.M(); }")]
    [InlineData("interface B { int P { get; set; } int this[int i] { get; } } interface D : B { int B.P { get => 0; set {} } int B.this[int i] => i; }")]
    [InlineData("interface B<T> { void M(); } interface D : B<int> { void B<int>.M() {} }")]
    [InlineData("interface I { ref int M() => ref Storage.X; } class Storage { public static int X; }")]
    public void Default_interface_member_forms_start_in_csharp8(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp8");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        using var latest = Parse(source, "CSharp14");
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("interface I { int x; }")]
    [InlineData("interface I { I() {} }")]
    [InlineData("interface I { ~I() {} }")]
    [InlineData("interface I { static int this[int i] => i; }")]
    [InlineData("interface I { int P { get; } = 3; }")]
    [InlineData("interface I { int P { get => 0; set; } }")]
    [InlineData("interface I { event System.Action E = delegate {}; }")]
    [InlineData("interface I { event System.Action E { add {} remove; } }")]
    [InlineData("interface I { static bool operator ==(I a, I b) => true; }")]
    [InlineData("interface I { static explicit operator int(I a) => 0; }")]
    [InlineData("interface I { static void M(); }")]
    [InlineData("interface I { static abstract void M(); }")]
    [InlineData("interface I { static virtual void M() {} }")]
    [InlineData("interface I { private void M(); }")]
    [InlineData("interface I { sealed void M(); }")]
    [InlineData("interface I { abstract void M() {} }")]
    [InlineData("interface I { private static int operator +(I a, I b) => 0; }")]
    [InlineData("interface I { static int operator +() => 0; }")]
    [InlineData("interface I { static int operator *(I a) => 0; }")]
    [InlineData("interface I { static bool operator !(I a, I b) => false; }")]
    [InlineData("interface I { static virtual I() {} }")]
    [InlineData("interface I { static extern I() {} }")]
    [InlineData("interface I { static const int C = 0; }")]
    [InlineData("interface I { public private int M() => 0; }")]
    [InlineData("interface I { sealed virtual void M() {} }")]
    [InlineData("interface I { int P { get; private set; } }")]
    [InlineData("partial interface I { static async partial void M(); }")]
    [InlineData("interface I { protected static I() {} }")]
    [InlineData("interface I<out T> { interface J { class C {} } }")]
    [InlineData("interface I { partial void M(); }")]
    [InlineData("interface I { protected int P { get; internal set; } }")]
    [InlineData("interface I { static extern event System.Action E = delegate {}; }")]
    [InlineData("partial interface I { new partial void M(); }")]
    [InlineData("interface I { private virtual interface J {} }")]
    [InlineData("interface I { new private new interface J {} }")]
    [InlineData("interface I { new private new int M() => 0; }")]
    [InlineData("interface I { static interface J {} }")]
    [InlineData("interface B { void M() {} } interface D : B { override void M() {} }")]
    [InlineData("interface B { void M() {} } interface D : B { public void B.M() {} }")]
    [InlineData("interface B { void M() {} } interface D : B { new void B.M() {} }")]
    [InlineData("interface B { void M() {} } interface D : B { void B.M(); }")]
    public void Invalid_interface_member_forms_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("interface I { int M(); int P { get; } int this[int i] { get; } event System.Action E; }")]
    [InlineData("interface I<T> { [A] new void M<U>() where U : T; }")]
    public void Legacy_interface_members_keep_their_typed_nodes(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(Shape(prior), Shape(current));

        static (string Kind, Nitrogen.TextSpan Span)[] Shape(ParseDocument parsed) =>
            Enumerable.Range(0, parsed.Tree.NodeCount)
                .Select(n => (parsed.Tree.Language!.GetKindName(parsed.Tree.Kind(n)), parsed.Tree.Span(n)))
                .ToArray();
    }

    [Fact]
    public void The_default_interface_module_composes_with_the_baseline()
    {
        const string source = "interface I { int M() { return 0; } class C {} }";
        var builder = CSharp1SafeComposition.CreateBuilder().Add(DefaultInterfaceMembersModule.Instance);
        using var parsed = builder.Build().Parse(source, CSharp1SafeComposition.Start);
        Assert.True(parsed.Success && !parsed.HasErrors);
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int extension = Assert.Single(nodes, n => ExtendedInterfaceMemberInterfaceMemberExtension.Is(tree, n));
        var member = ExtendedInterfaceMemberInterfaceMemberExtension.Create(tree, extension).Value;
        Assert.True(MethodDeclarationNode.Is(tree, member.Body.Index));
        Assert.Equal("int M() { return 0; }", tree.GetText(member.Index).ToString());
        Assert.Single(nodes, n => InterfaceNestedTypeInterfaceMemberExtension.Is(tree, n));
        Assert.Contains(CSharpSyntaxPolicy.Check(tree, new Version(7, 3)),
            issue => issue.Code == "CSN2011");
    }

    [Theory]
    [InlineData("interface I { private int P { get => ; } }")]
    [InlineData("interface I<out T> { new public class C {")]
    [InlineData("interface I { public static event System.Action E = ; }")]
    [InlineData("interface I { default(int) }")]
    public void Recovered_interface_members_report_syntax_errors(string source)
    {
        using var parsed = Parse(source, "CSharp8");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_named_profile_reports_default_interface_members()
    {
        const string feature = "csharp-8.0.default-interface-members";
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp8").Profile);
        Assert.Contains(feature, profile.RequestedFeatures);
        Assert.DoesNotContain(feature, profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "interface-members.cs", []));
}
