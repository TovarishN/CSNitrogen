using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9TopLevelStatementTests
{
    [Theory]
    [InlineData("System.Console.WriteLine(args.Length);")]
    [InlineData("using System; Console.WriteLine(1); class C {}")]
    [InlineData("using System; [assembly: CLSCompliant(true)] Console.WriteLine(1); namespace N { class C {} }")]
    [InlineData("int F() => 1; System.Console.WriteLine(F()); class C {}")]
    [InlineData("int x = 1; if (x != 0) { x++; } return x;")]
    [InlineData("using var f = new System.IO.MemoryStream();")]
    [InlineData("await System.Threading.Tasks.Task.Yield();")]
    [InlineData("await using var f = new System.IO.MemoryStream();")]
    [InlineData("await foreach (var x in Source()) { System.Console.WriteLine(x); }")]
    [InlineData("int @await = 1; System.Console.WriteLine(@await);")]
    [InlineData("int x = 1; ref int r = ref x; r++;")]
    [InlineData("void Local() { int await = 1; System.Console.WriteLine(await); } Local();")]
    [InlineData("async System.Threading.Tasks.Task Local() { await G(); } await Local();")]
    [InlineData("using Alias = System.String; Alias s = null; System.Console.WriteLine(s);")]
    [InlineData("[A] void F() {} F();")]
    [InlineData("; System.Console.WriteLine(1);")]
    [InlineData("await G(); class C { int await; void M() { await = 1; } }")]
    [InlineData("System.Collections.Generic.IEnumerable<int> F() { yield return 1; } F();")]
    [InlineData("int x = 1; ref int r = ref x; r++; async System.Threading.Tasks.Task F() { await G(); }")]
    [InlineData("{ F(); [assembly: System.CLSCompliant(true)] void F() {} }")]
    public void Top_level_statements_start_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        using var current = Parse(source, "CSharp9");
        using var latest = Parse(source, "CSharp14");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.True(latest.Accepted, string.Join(" | ", latest.Issues));
    }

    [Theory]
    [InlineData("class C {} System.Console.WriteLine(1);", "CSN2012")]
    [InlineData("System.Console.WriteLine(1); namespace N { class C {} } System.Console.WriteLine(2);", "CSN2012")]
    [InlineData("; /* gap */ ;", "CSN2012")]
    [InlineData("int await = 1;", "CSN2051")]
    [InlineData("lock (new object()) { await G(); }", "CSN2050")]
    [InlineData("yield return 1;", "CSN2022")]
    [InlineData("F(); [assembly: System.CLSCompliant(true)] void F() {}", "CSN2012")]
    [InlineData("F(); [module: System.CLSCompliant(true)] void F() {}", "CSN2012")]
    [InlineData("F(); [@assembly: System.CLSCompliant(true)] void F() {}", "CSN2012")]
    public void Compilation_unit_and_lexical_restrictions_apply(string source, string diagnostic)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == diagnostic);
    }

    [Theory]
    [InlineData("namespace N { System.Console.WriteLine(1); }")]
    [InlineData("System.Console.WriteLine(1); using System;")]
    [InlineData("System.Console.WriteLine(1); [assembly: A] class C {}")]
    [InlineData("return ref result;")]
    public void Invalid_placement_and_return_forms_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Theory]
    [InlineData("await G();")]
    [InlineData("await using var f = GetResource();")]
    [InlineData("await foreach (var item in Source()) {}")]
    public void Direct_async_operations_limit_ref_locals_before_csharp13(string operation)
    {
        string source = "int x = 1; ref int r = ref x; r++; " + operation;
        using var prior = Parse(source, "CSharp12");
        using var later = Parse(source, "CSharp13");
        Assert.Contains(prior.Issues, issue => issue.Code == "CSN2072");
        Assert.False(prior.Accepted);
        Assert.True(later.Accepted, string.Join(" | ", later.Issues));
    }

    [Fact]
    public void Typed_compilation_unit_retains_directives_statements_and_declarations()
    {
        const string source = "using System; [assembly: A] Console.WriteLine(1); return; class C {}";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var root = parsed.Root;
        Assert.Equal(1, root.Usings.Count);
        Assert.Equal(1, root.Attributes.Count);
        Assert.Equal(2, root.Members.Count);
        var statements = TopLevelStatementSequenceNamespaceMember.Create(parsed.Tree, root.Members[0].Index).Statements;
        Assert.Equal(2, statements.Count);
        Assert.Equal("Console.WriteLine(1);", parsed.Tree.GetText(statements[0].Index).ToString());
        Assert.Equal("return;", parsed.Tree.GetText(statements[1].Index).ToString());
        Assert.True(ClassTypeDeclarationTypeDeclaration.Is(parsed.Tree, root.Members[1].Index));
        Assert.Single(parsed.Classes);
    }

    [Fact]
    public void Top_level_statements_compose_without_enabling_namespace_statements()
    {
        const string source = "System.Console.WriteLine(1); class C {}";
        const string namespaceSource = "namespace N { System.Console.WriteLine(1); }";
        var builder = CSharp1Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp1Composition.Start);
        var language = builder.Add(TopLevelStatementsModule.Instance).Build();
        using var current = language.Parse(source, CSharp1Composition.Start);
        using var nested = language.Parse(namespaceSource, CSharp1Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        Assert.True(!nested.Success || nested.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.top-level-statements", profile.Features);
        Assert.DoesNotContain("csharp-9.0.top-level-statements", profile.MissingFeatures);
    }

    [Fact]
    public void Reparse_rechecks_the_file_statement_boundary_after_an_edit()
    {
        const string before = "System.Console.WriteLine(1); class C {}";
        const string after = "class C {} System.Console.WriteLine(1);";
        using var original = CSharpParser.ParseIncremental(new(before, "CSharp9", "edit.cs", []));
        using var changed = CSharpParser.Reparse(original, new(after, "CSharp9", "edit.cs", []),
            [TextChange.Between(before, after)]);
        Assert.True(original.Accepted);
        Assert.False(changed.Accepted);
        Assert.Contains(changed.Issues, issue => issue.Code == "CSN2012");
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "top-level-statements.cs", []));
}
