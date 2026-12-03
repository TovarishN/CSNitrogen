using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8StaticLocalFunctionTests
{
    [Theory]
    [InlineData("static void F() {}")]
    [InlineData("static T F<T>(T x) where T : class => x;")]
    [InlineData("static ref int F(ref int x) => ref x;")]
    [InlineData("static async Task F() { await G(); }")]
    [InlineData("async static Task F() => await G();")]
    [InlineData("static /* separator */ unsafe int* F(int* x) => x;")]
    [InlineData("unsafe static int* F(int* x) => x;")]
    [InlineData("static async unsafe Task F() {}")]
    [InlineData("unsafe async static Task F() {}")]
    [InlineData("static unsafe async Task F() {}")]
    [InlineData("unsafe static async Task F() {}")]
    [InlineData("async static unsafe Task F() {}")]
    [InlineData("async unsafe static Task F() {}")]
    public void Static_local_functions_start_in_csharp8(string declaration)
    {
        string source = "class C { void M() { " + declaration + " } }";
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("static static void F() {}")]
    [InlineData("static int x = 1;")]
    [InlineData("static async static Task F() {}")]
    [InlineData("unsafe async unsafe Task F() {}")]
    [InlineData("static async unsafe static Task F() {}")]
    [InlineData("static unsafe async unsafe Task F() {}")]
    [InlineData("static unsafe unsafe void F() {}")]
    public void Duplicate_modifiers_and_static_locals_are_rejected(string declaration)
    {
        using var parsed = Parse("class C { void M() { " + declaration + " } }", "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("static async unsafe")]
    [InlineData("async unsafe static")]
    [InlineData("unsafe static async")]
    public void Combined_modifiers_preserve_the_unsafe_await_rule(string modifiers)
    {
        string source = "class C { void M() { " + modifiers + " Task F() { await G(); } } }";
        using var parsed = Parse(source, "CSharp8");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2050");
    }

    [Fact]
    public void A_static_synchronous_function_resets_the_enclosing_async_context()
    {
        const string source = "class C { async Task M(){static int F(int await)=>await; await G();} }";
        using var parsed = Parse(source, "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void The_static_modifier_keeps_the_existing_local_function_view()
    {
        const string source = "class C { void M() { static void F() {} } }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => SynchronousLocalFunctionLocalFunctionDeclaration.Is(tree, n));
        var local = SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree, node);
        var modifier = StaticLocalFunctionModifierLocalFunctionModifier.Create(tree, local.Modifier.Value.Index);
        Assert.True(StaticLocalFunctionModifierLocalFunctionModifier.Is(tree, modifier.Index));
        Assert.Equal("static", tree.GetText(modifier.Keyword.Index).ToString());
        Assert.Equal("F", tree.GetText(local.Header.Name.Index).ToString());
    }

    [Fact]
    public void Static_local_functions_compose_without_unsafe_or_async_local_functions()
    {
        const string source = "class C { void M() { static void F() {} } }";
        var baseline = CSharp6Composition.CreateBuilder().Add(LocalFunctionsModule.Instance).Build();
        var withStatic = CSharp6Composition.CreateBuilder().Add(LocalFunctionsModule.Instance)
            .Add(StaticLocalFunctionsModule.Instance).Build();
        using var prior = baseline.Parse(source, CSharp6Composition.Start);
        using var current = withStatic.Parse(source, CSharp6Composition.Start);
        Assert.False(prior.Success);
        Assert.True(current.Success && !current.HasErrors);
    }

    [Theory]
    [InlineData("static unsafe void F() {}")]
    [InlineData("static async unsafe Task F() {}")]
    public void The_optional_combination_module_enables_joint_modifiers(string declaration)
    {
        string source = "class C { void M() { " + declaration + " } }";
        var withStatic = CSharp7_3Composition.CreateBuilder().Add(StaticLocalFunctionsModule.Instance).Build();
        var withCombination = CSharp7_3Composition.CreateBuilder().Add(StaticLocalFunctionsModule.Instance)
            .Add(StaticUnsafeLocalFunctionsModule.Instance).Build();
        using var prior = withStatic.Parse(source, CSharp7_3Composition.Start);
        using var current = withCombination.Parse(source, CSharp7_3Composition.Start);
        Assert.False(prior.Success);
        Assert.True(current.Success && !current.HasErrors);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "static-local-function.cs", []));
}
