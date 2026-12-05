using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10FileScopedNamespaceTests
{
    [Theory]
    [InlineData("namespace N;")]
    [InlineData("namespace A.@class; class C {} interface I {}")]
    [InlineData("using System; [assembly: CLSCompliant(true)] namespace N; using System.Text; struct S {}")]
    [InlineData("extern alias A; global using System.Text; using System; namespace N; extern alias B; using Alias = B::Type; class C {}")]
    [InlineData("namespace N; record R(int X); delegate void D();")]
    [InlineData("namespace N;\n#if HIDDEN\nnamespace Hidden {}\n#endif\nclass C {}")]
    public void File_scoped_namespaces_start_in_csharp10(string source)
    {
        using var prior = Parse(source, "CSharp9");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp10");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("namespace First; namespace Second;")]
    [InlineData("namespace N; namespace Other {}")]
    [InlineData("namespace Other {} namespace N;")]
    [InlineData("namespace Outer { namespace N; class C {} }")]
    [InlineData("class First {} namespace N; class C {}")]
    [InlineData("System.Console.WriteLine(0); namespace N;")]
    [InlineData("namespace N; System.Console.WriteLine(0);")]
    [InlineData("namespace N; class C {} using System;")]
    [InlineData("namespace N; global using System;")]
    [InlineData("namespace N; [assembly: System.CLSCompliant(true)] class C {}")]
    [InlineData("namespace N<T>;")]
    [InlineData("namespace A::B;")]
    [InlineData("namespace N;;")]
    public void Invalid_file_scoped_namespaces_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp10");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_typed_node_owns_namespace_directives_and_members()
    {
        const string source = "extern alias A; global using System.Text; using System; namespace Outer.Inner; extern alias B; using Alias = B::Type; class C {} record R;";
        using var parsed = Parse(source, "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var root = parsed.Root;
        Assert.True(root.ExternAliases.HasValue);
        Assert.True(root.GlobalUsings.HasValue);
        Assert.Equal(1, root.Usings.Count);
        Assert.Equal(1, root.Members.Count);
        var member = FileScopedNamespaceMemberNamespaceMember.Create(parsed.Tree, root.Members[0].Index);
        var ns = member.Declaration;
        Assert.Equal("Outer.Inner", parsed.Tree.GetText(ns.Name.Index).ToString());
        Assert.Equal(";", parsed.Tree.GetText(ns.Terminator.Index).ToString());
        Assert.True(ns.ExternAliases.HasValue);
        Assert.Equal(1, ns.Usings.Count);
        Assert.Equal(2, ns.Members.Count);
        Assert.True(ClassTypeDeclarationTypeDeclaration.Is(parsed.Tree, ns.Members[0].Index));
        Assert.True(RecordTypeDeclarationTypeDeclaration.Is(parsed.Tree, ns.Members[1].Index));
        Assert.Empty(parsed.Classes);
    }

    [Fact]
    public void Multiple_file_members_report_the_namespace_name_span()
    {
        const string source = "class First {} namespace N;";
        using var parsed = Parse(source, "CSharp10");
        var issue = Assert.Single(parsed.Issues, issue => issue.Code == "CSN2012");
        Assert.Equal("N", source.Substring(issue.Span.Start, issue.Span.Length));
    }

    [Fact]
    public void The_module_composes_over_csharp9()
    {
        const string source = "namespace N; using System; class C {}";
        var builder = CSharp9Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp9Composition.Start);
        using var current = builder.Add(FileScopedNamespacesModule.Instance).Build().Parse(source, CSharp9Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp10").Profile);
        Assert.Contains("csharp10.file-scoped-namespaces", profile.Features);
        Assert.DoesNotContain("csharp-10.0.file-scoped-namespaces", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "file-scoped.cs", []));
}
