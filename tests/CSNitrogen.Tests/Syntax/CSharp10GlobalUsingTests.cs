using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10GlobalUsingTests
{
    [Theory]
    [InlineData("global using System; class C {}")]
    [InlineData("global using static System.Math; class C {}")]
    [InlineData("global using Map = System.Collections.Generic.Dictionary<string, int>; class C {}")]
    [InlineData("global using global::System; using System.Text; namespace N { using System.IO; class C {} }")]
    [InlineData("extern alias A; global using S = A::N; using System; [assembly: CLSCompliant(true)] class C {}")]
    [InlineData("global /* comment */ using S = System.String; global using System.Text; System.Console.WriteLine(0);")]
    public void Global_usings_start_in_csharp10(string source)
    {
        using var prior = Parse(source, "CSharp9");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp10");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("using System; global using System.Text; class C {}")]
    [InlineData("global using System; extern alias A; class C {}")]
    [InlineData("namespace N { global using System; class C {} }")]
    [InlineData("class C {} global using System;")]
    [InlineData("System.Console.WriteLine(0); global using System;")]
    [InlineData("[assembly: System.CLSCompliant(true)] global using System;")]
    [InlineData("global using static S = System.Math;")]
    [InlineData("@global using System;")]
    [InlineData("global\u200c using System;")]
    [InlineData("global\\u005f using System;")]
    public void Invalid_global_usings_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp10");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_typed_compilation_unit_keeps_global_and_ordinary_usings_separate()
    {
        const string source = "extern alias A; global using static System.Math; global using S = A::N; using System.Text; class C {}";
        using var parsed = Parse(source, "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var root = parsed.Root;
        var globals = GlobalUsingListGlobalUsingDirectives.Create(parsed.Tree, root.GlobalUsings.Value.Index).Items;
        Assert.Equal(2, globals.Count);
        Assert.True(root.ExternAliases.HasValue);
        Assert.Equal(1, root.Members.Count);
        Assert.Equal(1, root.Usings.Count);
        var ordinary = UsingDirectiveNode.Create(parsed.Tree, root.Usings[0].Index);
        Assert.Equal("System.Text", parsed.Tree.GetText(ordinary.Name.Index).ToString());
        Assert.Equal("global", parsed.Tree.GetText(globals[0].Keyword.Index).ToString());
        var staticImport = UsingDirectiveNode.Create(parsed.Tree, globals[0].Directive.Index);
        var alias = UsingDirectiveNode.Create(parsed.Tree, globals[1].Directive.Index);
        Assert.True(staticImport.Static.HasValue);
        Assert.Equal("S =", parsed.Tree.GetText(alias.Alias.Value.Index).ToString());
        Assert.True(alias.NamePrefix.HasValue);
    }

    [Theory]
    [InlineData("CSharp1")]
    [InlineData("CSharp2")]
    public void The_historical_profile_leaves_the_global_using_slot_empty(string profile)
    {
        using var historical = Parse("using System; class C {}", profile);
        Assert.True(historical.Accepted, string.Join(" | ", historical.Issues));
        Assert.False(historical.Root.GlobalUsings.HasValue);
        Assert.Equal(1, historical.Root.Usings.Count);

        using var unsupported = Parse("global using System; class C {}", profile);
        Assert.False(unsupported.Accepted);
    }

    [Fact]
    public void Global_remains_an_ordinary_identifier()
    {
        using var parsed = Parse("class global { int global = 1; }", "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.False(parsed.Root.GlobalUsings.HasValue);
    }

    [Fact]
    public void The_module_composes_over_csharp9()
    {
        const string source = "global using System; class C {}";
        var builder = CSharp9Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp9Composition.Start);
        using var current = builder.Add(GlobalUsingDirectivesModule.Instance).Build().Parse(source, CSharp9Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp10").Profile);
        Assert.Contains("csharp10.global-using-directives", profile.Features);
        Assert.DoesNotContain("csharp-10.0.global-using-directives", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "global-usings.cs", []));
}
