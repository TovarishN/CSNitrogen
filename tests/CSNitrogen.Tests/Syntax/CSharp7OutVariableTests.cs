using CSNitrogen.Parsing;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp7OutVariableTests
{
    [Theory]
    [InlineData("class C { bool M()=>int.TryParse(\"1\",out var x); }")]
    [InlineData("class C { void M(){Use(out int x,out G<string>[] items);} }")]
    [InlineData("class C { void M(){Use(value:out int x);} }")]
    [InlineData("class C { object M(C c)=>c?.Use(out var x); }")]
    [InlineData("class C { bool F=Use(out int _); }")]
    [InlineData("class C { void M(){const bool local=Use(out int x);} }")]
    [InlineData("enum E { [A(Use(out int x))] X }")]
    [InlineData("class C { System.Func<bool> F=()=>Use(out int x); }")]
    [InlineData("class C { object M()=>from i in new[]{Use(out int x)?x:0} select i; }")]
    [InlineData("class C { object M()=>from i in new[]{1} join j in new[]{Use(out int x)?x:0} on i equals j select j; }")]
    [InlineData("class C { object M()=>from i in new[]{1} select new System.Func<bool>(()=>Use(out int x)); }")]
    public void Out_variable_arguments_start_in_csharp7(string source)
    {
        using var before = Parse(source, "CSharp6");
        using var after = Parse(source, "CSharp7");
        Assert.False(before.Accepted);
        Assert.True(after.Accepted, string.Join(" | ", after.Issues));
    }

    [Theory]
    [InlineData("class C { bool F=Use(out var x); }")]
    [InlineData("class C { bool F=Use(out int @_); }")]
    [InlineData("class C { const bool F=Use(out int x); }")]
    [InlineData("enum E { X=Use(out int x)?1:0 }")]
    [InlineData("class C { bool P{get;}=Use(out var x); }")]
    [InlineData("class C { C():this(Use(out var x)){} C(bool b){} }")]
    [InlineData("class C { object M()=>from i in new[]{1} from j in new[]{Use(out int x)?x:0} select j; }")]
    [InlineData("class C { object M()=>from i in new[]{1} select Use(out int x)?x:0; }")]
    [InlineData("class C { object M()=>from i in new[]{1} join j in new[]{2} on (Use(out int x)?x:0) equals j select j; }")]
    public void Initializer_and_query_body_declarations_start_in_csharp73(string source)
    {
        using var before = Parse(source, "CSharp7_2");
        using var after = Parse(source, "CSharp7_3");
        Assert.False(before.Accepted);
        Assert.Contains(before.Issues, issue => issue.Code == "CSN2003");
        Assert.True(after.Accepted, string.Join(" | ", after.Issues));
    }

    [Theory]
    [InlineData("Use(ref int x);")]
    [InlineData("Use(int x);")]
    [InlineData("Use(out void x);")]
    [InlineData("Use(out int x + 1);")]
    [InlineData("Use(out int x = 1);")]
    [InlineData("Use(out int (x));")]
    public void Out_declarations_require_one_plain_designation(string statement)
    {
        using var parsed = Parse("class C { void M(){" + statement + "} }", "CSharp7");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void The_argument_keeps_its_mode_value_and_typed_declaration()
    {
        const string source = "class C { void M(){Use(value:out G<int>[] x);Use(out x);Use(ref x);} }";
        using var parsed = Parse(source, "CSharp7");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var arguments = Enumerable.Range(0, tree.NodeCount)
            .Where(n => ArgumentNode.Is(tree, n))
            .Select(n => ArgumentNode.Create(tree, n)).ToArray();
        Assert.Equal(3, arguments.Length);
        var declared = Assert.Single(arguments.Where(argument => argument.Mode.HasValue &&
            OutVariableDeclarationPrefixOutVariablePrefix.Is(tree, argument.Mode.Value.Index)));
        Assert.True(declared.Name.HasValue);
        Assert.Equal("x", tree.GetText(declared.Value.Index).ToString());
        var prefix = OutVariableDeclarationPrefixOutVariablePrefix.Create(tree, declared.Mode.Value.Index);
        Assert.Equal("out", tree.GetText(prefix.Keyword.Index).ToString());
        Assert.Equal("G<int>[]", tree.GetText(prefix.Type.Index).ToString());
        Assert.Equal("out", tree.GetText(arguments[1].Mode.Value.Index).ToString());
        Assert.Equal("ref", tree.GetText(arguments[2].Mode.Value.Index).ToString());
    }

    [Fact]
    public void Out_declarations_compose_with_the_earlier_expression_grammar()
    {
        const string source = "class C { void M(){Use(out int x);} }";
        var baseline = CSharp6Composition.CreateBuilder().Build();
        var extended = CSharp6Composition.CreateBuilder().Add(OutVariablesModule.Instance).Build();
        using var prior = baseline.Parse(source, CSharp6Composition.Start);
        using var candidate = extended.Parse(source, CSharp6Composition.Start);
        Assert.False(prior.Success);
        Assert.True(candidate.Success && !candidate.HasErrors);
    }

    [Fact]
    public void Named_out_declarations_follow_the_named_argument_order_boundary()
    {
        const string source = "class C { void M(){Use(value:out int x, 1);} }";
        using var prior = Parse(source, "CSharp7_1");
        using var later = Parse(source, "CSharp7_2");
        Assert.False(prior.Accepted);
        Assert.Contains(prior.Issues, issue => issue.Code == "CSN2040");
        Assert.True(later.Accepted, string.Join(" | ", later.Issues));
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "out.cs", []));
}
