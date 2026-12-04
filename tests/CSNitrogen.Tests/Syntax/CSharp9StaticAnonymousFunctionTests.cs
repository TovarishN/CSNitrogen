using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9StaticAnonymousFunctionTests
{
    [Theory]
    [InlineData("class C { System.Func<int> F() => static () => 1; }")]
    [InlineData("class C { System.Func<int,int> F() => static x => x; }")]
    [InlineData("class C { System.Func<int,int,int> F() => static (x, y) => x + y; }")]
    [InlineData("class C { System.Func<int,int> F() => static (int x) => { return x; }; }")]
    [InlineData("class C { System.Func<int,int> F() => static async => async; }")]
    [InlineData("class C { System.Action F() => static delegate {}; }")]
    [InlineData("class C { System.Func<int,int> F() => static delegate(int x) { return x; }; }")]
    [InlineData("class C { System.Func<System.Threading.Tasks.Task> F() => static async () => await G(); }")]
    [InlineData("class C { System.Func<System.Threading.Tasks.Task> F() => async static () => await G(); }")]
    [InlineData("class C { System.Func<System.Threading.Tasks.Task> F() => static async delegate { await G(); }; }")]
    [InlineData("class C { System.Func<System.Threading.Tasks.Task> F() => async static delegate() { await G(); }; }")]
    [InlineData("class C { System.Func<int> F(int x) => x switch { _ => static () => 1 }; }")]
    [InlineData("class C { System.Func<int> F() => static () => throw new System.Exception(); }")]
    [InlineData("delegate ref int D(); class C { static int x; D F() => static () => ref x; }")]
    [InlineData("class C { System.Func<int,System.Threading.Tasks.Task<int>> F() => async static async => async; }")]
    [InlineData("delegate int D(); class C { D F() => (D)static delegate { return 1; }; }")]
    [InlineData("delegate int D(); class C { D F() => (D)(static () => 1); }")]
    [InlineData("class C { int F(int x, bool b) => x switch { _ when Test(static y => y > 0) && b => 1, _ => 0 }; }")]
    public void Static_anonymous_functions_start_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        using var latest = Parse(source, "CSharp14");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("class C { System.Action F() => static static () => {}; }")]
    [InlineData("class C { System.Func<object> F() => async static async () => null; }")]
    [InlineData("class C { System.Action F() => static async async delegate {}; }")]
    [InlineData("class C { System.Action F() => static delegate; }")]
    [InlineData("class C { async System.Threading.Tasks.Task F() { System.Action f = static () => { await G(); }; } }")]
    [InlineData("class C { async System.Threading.Tasks.Task F() { System.Action f = static delegate { await G(); }; } }")]
    [InlineData("class C { System.Action F() => static async delegate { lock (this) { await G(); } }; }")]
    [InlineData("class C { object F() => static async (ref int x) => await G(); }")]
    [InlineData("class C { object F() => async static delegate(out int x) { await G(); }; }")]
    [InlineData("class C { object F() => async static () => ref x; }")]
    [InlineData("class C { object F() => throw static () => new System.Exception(); }")]
    [InlineData("class C { object F(int x) => x switch { _ when static n => true => x, _ => null }; }")]
    [InlineData("class C { object F() => static () => { yield return 1; }; }")]
    [InlineData("delegate int D(); class C { D F() => (D)static () => 1; }")]
    [InlineData("class C { object F() => 1 + static () => 1; }")]
    [InlineData("class C { object F(object a) => a ?? static () => 1; }")]
    [InlineData("class C { object F() => !static () => true; }")]
    [InlineData("class C { object F() => (int)static () => 1; }")]
    public void Existing_expression_and_function_restrictions_apply(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void Typed_views_preserve_both_async_orders_and_existing_bodies()
    {
        const string source = "class C { System.Func<Task> F() => async /* gap */ static () => await G(); " +
            "System.Func<Task> H() => static async delegate() { await G(); }; }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int lambdaIndex = Assert.Single(nodes, n => StaticLambdaExpressionExpression.Is(tree, n));
        int methodIndex = Assert.Single(nodes, n => StaticAnonymousMethodExpressionExpression.Is(tree, n));
        var lambda = StaticLambdaExpressionExpression.Create(tree, lambdaIndex);
        var method = StaticAnonymousMethodExpressionExpression.Create(tree, methodIndex);
        Assert.True(lambda.Modifiers.Leading.HasValue);
        Assert.False(lambda.Modifiers.Trailing.HasValue);
        Assert.Equal("async", tree.GetText(lambda.Modifiers.Leading.Value.Index).ToString());
        Assert.Equal("static", tree.GetText(lambda.Modifiers.Static.Index).ToString());
        Assert.Equal("await G()", tree.GetText(lambda.Body.Index).ToString());
        Assert.False(method.Modifiers.Leading.HasValue);
        Assert.True(method.Modifiers.Trailing.HasValue);
        Assert.Equal("async", tree.GetText(method.Modifiers.Trailing.Value.Index).ToString());
        Assert.Equal("{ await G(); }", tree.GetText(method.Body.Index).ToString());
    }

    [Fact]
    public void Static_and_async_anonymous_function_support_compose_independently()
    {
        const string source = "class C { void M() { System.Func<int> f = static () => 1; } }";
        const string asyncSource = "class C { void M() { System.Func<int> f = async static () => 1; } }";
        var builder = CSharp3Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp3Composition.Start);

        var basic = builder.Add(StaticAnonymousFunctionsModule.Instance).Build();
        using var current = basic.Parse(source, CSharp3Composition.Start);
        using var noAsync = basic.Parse(asyncSource, CSharp3Composition.Start);
        using var withAsync = builder.Add(AsyncFunctionsModule.Instance).Build().Parse(asyncSource, CSharp3Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        Assert.True(!noAsync.Success || noAsync.HasErrors);
        Assert.True(withAsync.Success && !withAsync.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.static-anonymous-functions", profile.Features);
        Assert.DoesNotContain("csharp-9.0.static-anonymous-functions", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "static-anonymous-functions.cs", []));
}
