using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9LocalFunctionAttributeTests
{
    [Theory]
    [InlineData("class C { void M() { [A] void F() {} F(); } }")]
    [InlineData("class C { int M() { [method: A] [return: A] int F() => 1; return F(); } }")]
    [InlineData("class C { void M() { [A] static void F() {} F(); } }")]
    [InlineData("class C { void M() { [A] async System.Threading.Tasks.Task F() { await G(); } } }")]
    [InlineData("class C { void M() { [A] static async System.Threading.Tasks.Task F() => await G(); } }")]
    [InlineData("class C { void M() { [A] async static System.Threading.Tasks.Task F() => await G(); } }")]
    [InlineData("class C { void M() { [A] unsafe static void F() { int* p; } } }")]
    [InlineData("class C { void M() { [A] T F<[A] T>([A] T value) => value; } }")]
    [InlineData("class C { void M() { void F([A] params int[] values) {} } }")]
    [InlineData("class C { void M() { T F<[A] T>(T value) => value; } }")]
    [InlineData("class C { void M(int n) { switch (n) { default: [A] void F() {} break; } } }")]
    [InlineData("class C { void M() { [A] void F() { [A] void G() {} G(); } F(); } }")]
    [InlineData("class C { void M() { L: [A] void F() {} } }")]
    public void Local_function_attributes_start_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        using var latest = Parse(source, "CSharp14");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("class C { void M(bool b) { if (b) [A] void F() {} } }")]
    [InlineData("class C { void M() { [A] int value = 1; } }")]
    [InlineData("class C { void M() { [] void F() {} } }")]
    [InlineData("class C { void M() { static [A] void F() {} } }")]
    [InlineData("class C { void M() { [A] void F(); } }")]
    [InlineData("class C { void M() { [A] async System.Threading.Tasks.Task F() { lock (this) { await G(); } } } }")]
    [InlineData("class C { async System.Threading.Tasks.Task M() { [A] void F() { await G(); } } }")]
    public void Attributes_preserve_statement_and_function_body_restrictions(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void Typed_statement_exposes_attributes_and_the_original_function_view()
    {
        const string source = "class C { void M() { [method: A] [return: B] static int F([P] int x) => x; void G() {} } }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int node = Assert.Single(nodes, n => AttributedLocalFunctionStatementStatement.Is(tree, n));
        var statement = AttributedLocalFunctionStatementStatement.Create(tree, node);
        Assert.Equal(2, statement.Attributes.Count);
        Assert.Equal("[method: A]", tree.GetText(statement.Attributes[0].Index).ToString());
        Assert.Equal("[return: B]", tree.GetText(statement.Attributes[1].Index).ToString());
        Assert.True(SynchronousLocalFunctionLocalFunctionDeclaration.Is(tree, statement.Value.Index));
        var function = SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree, statement.Value.Index);
        Assert.Equal("F", tree.GetText(function.Header.Name.Index).ToString());
        Assert.Equal("=> x;", tree.GetText(function.Body.Index).ToString());
        Assert.Single(nodes, n => LocalFunctionStatementStatement.Is(tree, n));
    }

    [Fact]
    public void Declaration_attributes_compose_over_existing_local_functions()
    {
        const string source = "class C { void M() { [A] void F() {} } }";
        var builder = CSharp7Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp7Composition.Start);
        using var current = builder.Add(LocalFunctionAttributesModule.Instance).Build().Parse(source, CSharp7Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.local-function-attributes", profile.Features);
        Assert.DoesNotContain("csharp-9.0.attributes-on-local-functions", profile.MissingFeatures);
        Assert.Contains("csharp-9.0.extern-local-functions", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "local-function-attributes.cs", []));
}
