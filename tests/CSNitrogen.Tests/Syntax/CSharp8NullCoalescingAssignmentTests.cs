using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp8NullCoalescingAssignmentTests
{
    [Theory]
    [InlineData("class C { void M(string a, string b) { a??=b; } }")]
    [InlineData("class C { string M(string[] a, string b) => a[0] ??= b; }")]
    [InlineData("class C { string P { get; set; } string M(string b) => P ??= b; }")]
    [InlineData("class C { T M<T>(T a, T b) => a ??= b; }")]
    [InlineData("class C { void M(string a, string b) { for(a ??= b; a == null; a ??= b){} } }")]
    [InlineData("class C { string M(string a, string b) => a ??= b ?? throw new System.Exception(); }")]
    public void Null_coalescing_assignment_starts_in_csharp8(string source)
    {
        using var prior = Parse(source, "CSharp7_3");
        using var current = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("a ?? = b")]
    [InlineData("a ? ?= b")]
    [InlineData("a+b ??= c")]
    [InlineData("a??b??=c")]
    [InlineData("a ??= throw new System.Exception()")]
    [InlineData("(a,b) ??= c")]
    public void Null_coalescing_assignment_obeys_operator_and_operand_syntax(string expression)
    {
        using var parsed = Parse("class C { object M(object a, object b, object c) => " + expression + "; }", "CSharp8");
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void Assignments_nest_to_the_right_and_coalescing_binds_more_tightly()
    {
        const string source = "class C { object M(object a, object b, object c, object d) => a??=b??=c??d; }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var assignments = Enumerable.Range(0, tree.NodeCount)
            .Where(n => NullCoalescingAssignmentExpressionExpression.Is(tree, n)).ToArray();
        Assert.Equal(2, assignments.Length);
        var outer = NullCoalescingAssignmentExpressionExpression.Create(tree, assignments[0]);
        Assert.Equal(assignments[1], outer.Value.Index);
        var inner = NullCoalescingAssignmentExpressionExpression.Create(tree, outer.Value.Index);
        Assert.Equal("??=", tree.GetText(outer.Operator.Index).ToString());
        Assert.Equal("??=", tree.GetText(inner.Operator.Index).ToString());
        Assert.True(NullCoalescingExpressionExpression.Is(tree, inner.Value.Index));
        Assert.Equal("c??d", tree.GetText(inner.Value.Index).ToString());
    }

    [Theory]
    [InlineData("class C { static string s; [A(s ??= null)] void M(){} }", "CSN2006")]
    [InlineData("class C { object M(string s) => new List<string>{s ??= null}; }", "CSN2030")]
    [InlineData("class C { void M(string s){switch(s){case (s ??= null):break;}} }", "CSN2075")]
    public void Null_coalescing_assignment_reuses_non_assignment_context_checks(string source, string diagnostic)
    {
        using var parsed = Parse(source, "CSharp8");
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == diagnostic);
    }

    [Fact]
    public void Ordinary_assignments_keep_their_token_view()
    {
        const string source = "class C { object M(object a, object b, object c) => a=b??=c; }";
        using var parsed = Parse(source, "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int ordinary = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => AssignmentExpressionExpression.Is(tree, n));
        var assignment = AssignmentExpressionExpression.Create(tree, ordinary);
        Nitrogen.Token originalOperator = assignment.Operator;
        Assert.Equal("=", tree.GetText(originalOperator.Index).ToString());
        Assert.True(NullCoalescingAssignmentExpressionExpression.Is(tree, assignment.Value.Index));
    }

    [Fact]
    public void The_operator_module_is_independently_selectable()
    {
        const string source = "class C { void M(object a, object b) { a??=b; } }";
        var baseline = CSharp1SafeComposition.CreateBuilder().Build();
        var extended = CSharp1SafeComposition.CreateBuilder().Add(NullCoalescingAssignmentModule.Instance).Build();
        using var prior = baseline.Parse(source, CSharp1SafeComposition.Start);
        using var current = extended.Parse(source, CSharp1SafeComposition.Start);
        Assert.False(prior.Success);
        Assert.True(current.Success && !current.HasErrors);
    }

    [Fact]
    public void The_named_profile_reports_the_operator_as_supported()
    {
        const string inventoryId = "csharp-8.0.null-coalescing-assignment";
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp8").Profile);
        Assert.Contains(inventoryId, profile.RequestedFeatures);
        Assert.DoesNotContain(inventoryId, profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "coalescing-assignment.cs", []));
}
