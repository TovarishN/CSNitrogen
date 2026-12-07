using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public class CSharp12UsingTypeAliasTests
{
    [Theory]
    [InlineData("using N = int;")]
    [InlineData("using N = int?;")]
    [InlineData("using N = (int X, int Y);")]
    [InlineData("using N = string?[];")]
    [InlineData("using unsafe N = int*;")]
    [InlineData("using unsafe N = delegate*<int, void>;")]
    [InlineData("using unsafe N = System.String;")]
    [InlineData("using static unsafe System.Math;")]
    [InlineData("global using N = int[];")]
    [InlineData("namespace X { using N = int[]; }")]
    [InlineData("namespace X; using N = int[];")]
    public void New_directives_start_in_csharp12(string source)
    {
        using var prior = Parse(source, "CSharp11");
        Assert.False(prior.Accepted);
        foreach (string profile in new[] { "CSharp12", "CSharp13", "CSharp14" })
        {
            using var current = Parse(source, profile);
            Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        }
    }

    [Theory]
    [InlineData("using N = int*;")]
    [InlineData("using N = (int*, int);")]
    [InlineData("using N = delegate*<int, void>;")]
    [InlineData("using N = string?;")]
    [InlineData("using N = object?;")]
    [InlineData("using N = string[]?;")]
    [InlineData("using unsafe System;")]
    [InlineData("using unsafe static System.Math;")]
    [InlineData("using static unsafe int;")]
    [InlineData("using N = ref int;")]
    [InlineData("using N = void;")]
    [InlineData("using file = int;")]
    [InlineData("using required = int;")]
    [InlineData("using scoped = int;")]
    [InlineData("using System; global using N = int;")]
    [InlineData("namespace X { global using N = int; }")]
    public void Invalid_directives_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp12");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void Using_items_preserve_scope_order_and_named_node_fields()
    {
        const string source = "global using N = int; global using System.Text; global using static unsafe System.Math; "
            + "using System; using T = int[]; using S = System.String; "
            + "namespace X { using System.IO; using unsafe P = int*; using System.Linq; }";
        using var parsed = Parse(source, "CSharp12");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var root = parsed.Root;
        var globals = GlobalUsingListGlobalUsingDirectives.Create(tree, root.GlobalUsings.Value.Index).Items;
        Assert.Equal(3, globals.Count);
        Assert.True(UsingTypeAliasUsingDirectiveItem.Is(tree, globals[0].Directive.Index));
        Assert.True(UsingDirectiveNode.Is(tree, globals[1].Directive.Index));
        Assert.True(UnsafeStaticUsingUsingDirectiveItem.Is(tree, globals[2].Directive.Index));
        Assert.Equal(3, root.Usings.Count);
        Assert.True(UsingDirectiveNode.Is(tree, root.Usings[0].Index));
        Assert.True(UsingTypeAliasUsingDirectiveItem.Is(tree, root.Usings[1].Index));
        Assert.True(UsingDirectiveNode.Is(tree, root.Usings[2].Index));
        var namedAlias = UsingDirectiveNode.Create(tree, root.Usings[2].Index);
        Assert.Equal("System.String", tree.GetText(namedAlias.Name.Index).ToString());
        Assert.Equal("S =", tree.GetText(namedAlias.Alias.Value.Index).ToString());

        var ns = NamespaceDeclarationNode.Create(tree, root.Members[0].Index);
        Assert.Equal(3, ns.Usings.Count);
        Assert.True(UsingDirectiveNode.Is(tree, ns.Usings[0].Index));
        Assert.True(UsingTypeAliasUsingDirectiveItem.Is(tree, ns.Usings[1].Index));
        Assert.True(UsingDirectiveNode.Is(tree, ns.Usings[2].Index));
    }

    [Fact]
    public void The_module_composes_over_csharp11()
    {
        const string source = "using N = int[]; class C {}";
        var builder = CSharp11Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp11Composition.Start);
        using var current = builder.Add(UsingTypeAliasesModule.Instance).Build().Parse(source, CSharp11Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var item = CompilationUnitNode.Create(current.Tree, current.Tree.Root).Usings[0];
        Assert.True(UsingTypeAliasUsingDirectiveItem.Is(current.Tree, item.Index));

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp12").Profile);
        Assert.Contains("csharp12.using-type-aliases", profile.Features);
        Assert.DoesNotContain("csharp-12.0.using-aliases-for-any-type", profile.MissingFeatures);
    }

    [Fact]
    public void Incremental_edits_switch_between_named_and_type_aliases()
    {
        const string before = "using A = System.Int32; class C {} class D {}";
        const string after = "using A = int[]; class C {} class D {}";
        using var original = CSharpParser.ParseIncremental(Request(before, "CSharp12"));
        using var changed = CSharpParser.Reparse(original, Request(after, "CSharp12"), [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(Request(after, "CSharp12"));
        Assert.True(original.Accepted);
        Assert.True(changed.Accepted);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(UsingDirectiveNode.Is(original.Tree, original.Root.Usings[0].Index));
        Assert.True(UsingTypeAliasUsingDirectiveItem.Is(changed.Tree, changed.Root.Usings[0].Index));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(Request(source, profile));

    private static ParseRequest Request(string source, string profile) =>
        new(source, profile, "using-aliases.cs", []);
}
