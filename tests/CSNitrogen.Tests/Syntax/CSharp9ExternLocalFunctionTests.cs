using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9ExternLocalFunctionTests
{
    [Theory]
    [InlineData("class C { void M() { static extern void F(); } }")]
    [InlineData("class C { void M() { extern static int F(int x); } }")]
    [InlineData("class C { void M() { [A] extern static T F<[A] T>([A] T value) where T : class; } }")]
    [InlineData("class C { void M() { static extern ref int F(); } }")]
    [InlineData("class C { void M() { static unsafe extern int* F(int* x); } }")]
    [InlineData("class C { void M() { extern static unsafe int* F(int* x); } }")]
    [InlineData("class C { void M() { static async extern System.Threading.Tasks.Task F(); } }")]
    [InlineData("class C { void M() { extern async static System.Threading.Tasks.Task F(); } }")]
    [InlineData("class C { void M() { unsafe async extern static System.Threading.Tasks.Task F(); } }")]
    [InlineData("class C { async System.Threading.Tasks.Task M() { static extern int F(ref int await); await G(); } }")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M() { static extern void F(in int x); yield return 1; } }")]
    [InlineData("class C { void M() { static extern async unsafe System.Threading.Tasks.Task F(); } }")]
    [InlineData("class async {} class C { void M() { static extern async F(int await); } }")]
    [InlineData("class async<T> {} class C { void M() { static extern async<int> F(int await); } }")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M() { static extern void F(ref int x, out int y); yield return 1; } }")]
    public void Extern_local_functions_start_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        using var latest = Parse(source, "CSharp14");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("extern void F();")]
    [InlineData("static void F();")]
    [InlineData("static extern void F() {}")]
    [InlineData("static extern int F() => 1;")]
    [InlineData("static extern static void F();")]
    [InlineData("extern static extern void F();")]
    [InlineData("static extern async async System.Threading.Tasks.Task F();")]
    [InlineData("static extern unsafe unsafe void F();")]
    [InlineData("static async extern ref int F();")]
    [InlineData("static extern async System.Threading.Tasks.Task F(ref int x);")]
    [InlineData("static extern async System.Threading.Tasks.Task F(int await);")]
    [InlineData("static unsafe extern async System.Threading.Tasks.Task F(int* x);")]
    [InlineData("static extern void F()")]
    public void Extern_local_function_restrictions_are_source_local(string declaration)
    {
        using var parsed = Parse($"class C {{ void M() {{ {declaration} }} }}", "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void External_function_view_preserves_modifiers_header_and_semicolon()
    {
        const string source = "class C { void M() { [A] extern /* gap */ unsafe static int* F(int* x); } }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int index = Assert.Single(nodes, n => ExternLocalFunctionLocalFunctionDeclaration.Is(tree, n));
        int attributed = Assert.Single(nodes, n => AttributedLocalFunctionStatementStatement.Is(tree, n));
        Assert.Equal(index, AttributedLocalFunctionStatementStatement.Create(tree, attributed).Value.Index);
        var function = ExternLocalFunctionLocalFunctionDeclaration.Create(tree, index);
        var modifiers = function.Modifiers.Items;
        Assert.Equal(new[] { "extern", "unsafe", "static" },
            Enumerable.Range(0, modifiers.Count).Select(n => tree.GetText(modifiers[n].Index).ToString()));
        Assert.Equal("int*", tree.GetText(function.Return.Index).ToString());
        Assert.Equal("F(int* x)", tree.GetText(function.Header.Index).ToString());
        Assert.Equal(";", tree.GetText(function.Terminator.Index).ToString());
    }

    [Fact]
    public void Async_and_unsafe_modifiers_compose_independently()
    {
        const string plain = "class C { void M() { static extern void F(); } }";
        const string asyncDeclaration = "class C { void M() { static extern async Task F(); } }";
        const string unsafeDeclaration = "class C { void M() { static extern unsafe int* F(); } }";
        static Nitrogen.LanguageBuilder CreateBaseBuilder() =>
            CSharp6Composition.CreateBuilder().Add(LocalFunctionsModule.Instance).Add(StaticLocalFunctionsModule.Instance);

        var builder = CreateBaseBuilder();
        using var prior = builder.Build().Parse(plain, CSharp6Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);

        builder.Add(ExternLocalFunctionsModule.Instance);
        var basic = builder.Build();
        using var current = basic.Parse(plain, CSharp6Composition.Start);
        using var noAsync = basic.Parse(asyncDeclaration, CSharp6Composition.Start);
        using var noUnsafe = basic.Parse(unsafeDeclaration, CSharp6Composition.Start);
        Assert.True(current.Success && !current.HasErrors);
        Assert.True(!noAsync.Success || noAsync.HasErrors);
        Assert.True(!noUnsafe.Success || noUnsafe.HasErrors);

        using var withAsync = builder.Add(AsyncLocalFunctionsModule.Instance).Build().Parse(asyncDeclaration, CSharp6Composition.Start);
        var unsafeOnly = CreateBaseBuilder().Add(ExternLocalFunctionsModule.Instance).Add(UnsafeLocalFunctionsModule.Instance).Build();
        using var withUnsafe = unsafeOnly.Parse(unsafeDeclaration, CSharp6Composition.Start);
        using var stillNoAsync = unsafeOnly.Parse(asyncDeclaration, CSharp6Composition.Start);
        Assert.True(withAsync.Success && !withAsync.HasErrors);
        Assert.True(withUnsafe.Success && !withUnsafe.HasErrors);
        Assert.True(!stillNoAsync.Success || stillNoAsync.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.extern-local-functions", profile.Features);
        Assert.DoesNotContain("csharp-9.0.extern-local-functions", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "extern-local-functions.cs", []));
}
