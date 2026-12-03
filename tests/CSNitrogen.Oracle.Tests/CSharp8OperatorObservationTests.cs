using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8OperatorObservationTests
{
    [Theory]
    [InlineData("class C { string M(string a,string b) => a??=b; }")]
    [InlineData("class C { T M<T>(T a,T b) => a??=b; }")]
    [InlineData("class C { string M(string a,string b) => a??=b??throw new System.Exception(); }")]
    public void Null_coalescing_assignment_compiles_from_csharp8(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8370");
        var after = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var assignment = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>());
        Assert.Equal(SyntaxKind.CoalesceAssignmentExpression, assignment.Kind());
        Assert.Equal("??=", assignment.OperatorToken.Text);
    }

    [Theory]
    [InlineData("a[^1]", false, false, false, 1)]
    [InlineData("a[^1..^2]", true, true, true, 2)]
    [InlineData("a[1..]", true, true, false, 0)]
    [InlineData("a[..1]", true, false, true, 0)]
    [InlineData("a[..]", true, false, false, 0)]
    public void Index_and_range_operands_compile_from_csharp8(string expression, bool hasRange,
        bool hasLeft, bool hasRight, int indexCount)
    {
        string source = $"class C {{ object M(int[] a) => {expression}; }}";
        var before = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8370");
        var after = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var nodes = after.Tree.GetRoot().DescendantNodes().ToArray();
        Assert.Equal(indexCount, nodes.Count(n => n.IsKind(SyntaxKind.IndexExpression)));
        if (hasRange)
        {
            var range = Assert.Single(nodes.OfType<RangeExpressionSyntax>());
            Assert.Equal(hasLeft, range.LeftOperand is not null);
            Assert.Equal(hasRight, range.RightOperand is not null);
            Assert.Equal("..", range.OperatorToken.Text);
        }
        else
        {
            Assert.Empty(nodes.OfType<RangeExpressionSyntax>());
        }
    }

    [Fact]
    public void Unconstrained_coalescing_reuses_existing_syntax()
    {
        const string source = "class C { T M<T>(T a,T b) => a??b; }";
        using var prior = CSharpParser.Parse(new(source, "CSharp7_3", "coalescing.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp8", "coalescing.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        Assert.DoesNotContain(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics,
            d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void A_direct_throw_is_rejected_as_an_assignment_operand()
    {
        const string source = "class C { string M(string a) => a??=throw new System.Exception(); }";
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS8115");
    }
}
