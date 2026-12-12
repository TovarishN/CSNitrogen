using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14NullConditionalAssignmentObservationTests
{
    private const string Members = "class C { public C Next; public int P; public string S; "
        + "public int this[int i] { get => P; set => P = value; } public ref int R() => ref P; ";

    [Theory]
    [InlineData("void M(C c) { c?.P = 1; }", "c?.P = 1")]
    [InlineData("void M(C c) { c?[0] += 1; }", "c?[0] += 1")]
    [InlineData("void M(C c) { c?.S ??= \"a\"; }", "c?.S ??= \"a\"")]
    [InlineData("void M(C c) { c?.Next?.P >>>= 1; }", "c?.Next?.P >>>= 1")]
    [InlineData("void M(C c) { c?.R() = 1; }", "c?.R() = 1")]
    [InlineData("int? M(C a, C b) => a?.P + b?.P = 1;", "b?.P = 1")]
    public void Assignment_operand_and_operator_match_Roslyn(string member, string authoredAssignment)
    {
        string source = Members + member + "}";
        var older = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Contains(older.GetDiagnostics(), d => d.Id == "CS9260");
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.DoesNotContain(compiler.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);

        var conditional = Assert.Single(compiler.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .OfType<ConditionalAccessExpressionSyntax>(), node => node.ToString() == authoredAssignment);
        ExpressionSyntax consequence = conditional.WhenNotNull;
        while (consequence is ConditionalAccessExpressionSyntax nested)
            consequence = nested.WhenNotNull;
        var roslynAssignment = Assert.IsType<AssignmentExpressionSyntax>(consequence);
        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var tree = document.Tree;
        int index = Assert.Single(Enumerable.Range(0, tree.NodeCount), node => ConditionalAccessAssignmentExpression.Is(tree, node));
        var parsed = ConditionalAccessAssignmentExpression.Create(tree, index);
        Assert.Equal((conditional.Span.Start, conditional.Span.Length), (tree.Span(index).Start, tree.Span(index).Length));
        Assert.Equal(roslynAssignment.OperatorToken.Span.Start, tree.Span(parsed.Operator.Index).Start);
        Assert.Equal(roslynAssignment.Right.ToString(), tree.GetText(parsed.Value.Value.Index).ToString());
    }
}
