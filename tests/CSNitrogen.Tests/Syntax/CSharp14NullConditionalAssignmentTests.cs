using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14NullConditionalAssignmentTests
{
    [Theory]
    [InlineData("=")]
    [InlineData("+=")]
    [InlineData("-=")]
    [InlineData("*=")]
    [InlineData("/=")]
    [InlineData("%=")]
    [InlineData("&=")]
    [InlineData("|=")]
    [InlineData("^=")]
    [InlineData("<<=")]
    [InlineData(">>=")]
    [InlineData(">>>=")]
    [InlineData("??=")]
    public void Every_assignment_operator_has_a_typed_conditional_element_assignment(string op)
    {
        using var document = Parse($"void M() {{ receiver?[index] {op} a + b * c; }}");
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var assignment = Assert.Single(Assignments(document.Tree));
        Assert.Equal("receiver", document.Tree.GetText(assignment.Receiver.Index).ToString());
        Assert.Equal("?[index]", document.Tree.GetText(assignment.First.Index).ToString());
        Assert.Equal(op, document.Tree.GetText(assignment.Operator.Index).ToString());
        Assert.Equal("AddExpression", Kind(document.Tree, assignment.Value.Value.Index));
        Assert.Equal("a + b * c", document.Tree.GetText(assignment.Value.Value.Index).ToString());
    }

    [Theory]
    [InlineData("a?.P + b?.P = 1", "AddExpression", "b?.P = 1")]
    [InlineData("(a?.P = 1) ?? 0", "ParenthesizedExpression", "a?.P = 1")]
    [InlineData("p ? [0] : b?[0] = 2", "ConditionalOperand", "b?[0] = 2")]
    public void The_conditional_assignment_stays_in_its_operand(string expression, string parent, string span)
    {
        using var document = Parse($"object M() => {expression};");
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var assignment = Assert.Single(Assignments(document.Tree));
        Assert.Equal(parent, Kind(document.Tree, document.Tree.Parent(assignment.Index)));
        Assert.Equal(span, document.Tree.GetText(assignment.Index).ToString());
    }

    [Fact]
    public void The_guarded_path_preserves_conditional_and_dependent_steps()
    {
        using var document = Parse("void M() { a?.B![i]?.C.R<int>() ??= b?.P = fallback(); }");
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var outer = Assignments(document.Tree).Single(node => document.Tree.GetText(node.Receiver.Index).SequenceEqual("a"));
        Assert.Equal(
            new[] { "SuppressionBinding", "ElementBinding", "ConditionalBinding", "MemberBinding", "InvocationBinding" },
            Enumerable.Range(0, outer.Rest.Count).Select(i => Kind(document.Tree, outer.Rest[i].Index)));
        var inner = ConditionalAccessAssignmentExpression.Create(document.Tree, outer.Value.Value.Index);
        Assert.Equal("b?.P = fallback()", document.Tree.GetText(inner.Index).ToString());
    }

    [Fact]
    public void Both_ternary_arms_can_assign_to_conditional_indexers()
    {
        using var document = Parse("object M() => p ? a?[0] += 1 : b?[0] = 2;");
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        Assert.Equal(new[] { "a?[0] += 1", "b?[0] = 2" },
            Assignments(document.Tree).Select(node => document.Tree.GetText(node.Index).ToString()));
    }

    [Theory]
    [InlineData("CSharp6", "a?.P = 1")]
    [InlineData("CSharp8", "a?.P ??= 1")]
    [InlineData("CSharp13", "a?[0] += 1")]
    [InlineData("CSharp13", "a?.B.P >>>= 1")]
    public void Older_profiles_report_unavailable_conditional_assignment(string profile, string assignment)
    {
        using var document = Parse($"void M() {{ {assignment}; }}", profile);
        Assert.False(document.Accepted);
        Assert.Contains(document.Issues, issue => issue.Category == IssueCategory.UnavailableFeature);
        Assert.Empty(Assignments(document.Tree));
    }

    [Theory]
    [InlineData("(a?.P) = 1")]
    [InlineData("a?.P = ref value")]
    [InlineData("a?.P++")]
    [InlineData("--a?.P")]
    [InlineData("(a?.P, b?.P) = (1, 2)")]
    [InlineData("(var x, a?.P) = (1, 2)")]
    [InlineData("a?.P! = 1")]
    [InlineData("a?.P!! = 1")]
    [InlineData("a?.P[x: 1, x: 2] = 3")]
    public void Unsupported_conditional_write_forms_are_rejected(string expression)
    {
        using var document = Parse($"void M() {{ {expression}; }}");
        Assert.False(document.Accepted);
        Assert.Contains(document.Issues, issue => issue.Category == IssueCategory.Syntax);
    }

    [Theory]
    [InlineData("void M() { (a?.B).P = 1; }")]
    [InlineData("void M() { x[a?.P] = 1; }")]
    [InlineData("void M() { x = a?.P; }")]
    [InlineData("object M() => a?.P == b;")]
    [InlineData("object M() => a?.P != b;")]
    public void Existing_reads_and_outer_assignments_keep_their_shapes(string member)
    {
        using var document = Parse(member);
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        Assert.Empty(Assignments(document.Tree));
    }

    [Fact]
    public void Incremental_edit_replaces_a_conditional_read_with_an_assignment()
    {
        var request = new ParseRequest("class C { int Other; object M() => a?.P == b; }", "CSharp14", "test.cs", []);
        var edited = request with { Source = request.Source.Replace("==", "=", StringComparison.Ordinal) };
        using var before = CSharpParser.ParseIncremental(request);
        using var incremental = CSharpParser.Reparse(before, edited, [TextChange.Between(request.Source, edited.Source)]);
        using var full = CSharpParser.Parse(edited);
        Assert.Empty(Assignments(before.Tree));
        Assert.True(incremental.Accepted, string.Join("\n", incremental.Issues));
        Assert.Equal(SyntaxDumper.Dump(full.Tree), SyntaxDumper.Dump(incremental.Tree));
        Assert.Single(Assignments(incremental.Tree));
    }

    private static ParseDocument Parse(string member, string profile = "CSharp14") =>
        CSharpParser.Parse(new($"class C {{ {member} }}", profile, "test.cs", []));

    private static IEnumerable<ConditionalAccessAssignmentExpression> Assignments(SyntaxTree tree) =>
        Enumerable.Range(0, tree.NodeCount)
            .Where(node => ConditionalAccessAssignmentExpression.Is(tree, node))
            .Select(node => ConditionalAccessAssignmentExpression.Create(tree, node));

    private static string Kind(SyntaxTree tree, int node) => tree.Language!.GetKindName(tree.Kind(node));
}
