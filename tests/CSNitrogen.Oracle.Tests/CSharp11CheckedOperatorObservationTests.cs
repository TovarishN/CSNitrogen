using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11CheckedOperatorObservationTests
{
    [Theory]
    [InlineData("+", 2)]
    [InlineData("-", 2)]
    [InlineData("*", 2)]
    [InlineData("/", 2)]
    [InlineData("-", 1)]
    [InlineData("++", 1)]
    [InlineData("--", 1)]
    public void Checked_arithmetic_declarations_compile_from_csharp11(string token, int arity)
    {
        string parameters = arity == 1 ? "S x" : "S x, S y";
        string source = $"struct S {{ public static S operator {token}({parameters}) => x; public static S operator checked {token}({parameters}) => x; }}";
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var checkedOperator = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<OperatorDeclarationSyntax>(),
            declaration => declaration.CheckedKeyword.IsKind(SyntaxKind.CheckedKeyword));
        Assert.Equal(token, checkedOperator.OperatorToken.Text);
        Assert.Equal(arity, checkedOperator.ParameterList.Parameters.Count);
    }

    [Fact]
    public void Checked_explicit_conversions_compile_from_csharp11()
    {
        const string source = """
            struct S
            {
                public static explicit operator int(S x) => 1;
                public static explicit operator checked int(S x) => 2;
            }
            """;
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var conversion = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<ConversionOperatorDeclarationSyntax>(),
            declaration => declaration.CheckedKeyword.IsKind(SyntaxKind.CheckedKeyword));
        Assert.True(conversion.ImplicitOrExplicitKeyword.IsKind(SyntaxKind.ExplicitKeyword));
    }

    [Theory]
    [InlineData("struct S { public static S operator checked +(S x) => x; }", "CS9023")]
    [InlineData("struct S { public static S operator checked >>>(S x, int n) => x; }", "CS9023")]
    [InlineData("struct S { public static implicit operator checked int(S x) => 2; }", "CS9024")]
    [InlineData("struct S { public static S operator unchecked -(S x) => x; }", "CS9027")]
    [InlineData("struct S { private static S operator checked +(S x,S y) => x; }", "CS0558")]
    [InlineData("struct S { public static S operator checked +(S x,S y) => x; }", "CS9025")]
    [InlineData("interface I { new public static I operator checked +(I x,I y) => y; }", "CS0106")]
    [InlineData("interface I { public new static I operator checked +(I x,I y) => y; }", "CS0106")]
    [InlineData("interface I { public static async I operator checked +(I x,I y) => y; }", "CS0106")]
    public void Roslyn_reports_invalid_forms_and_missing_pairs(string source, string diagnostic)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void The_compiler_selects_checked_and_regular_overloads_from_the_evaluation_context()
    {
        const string source = """
            struct S
            {
                public static S operator +(S x, S y) => x;
                public static S operator checked +(S x, S y) => y;
                S Checked(S x, S y) => checked(x + y);
                S Unchecked(S x, S y) => unchecked(x + y);
            }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp11);
        var tree = compilation.SyntaxTrees.Single();
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var model = compilation.GetSemanticModel(tree);
        var selected = tree.GetRoot().DescendantNodes().OfType<BinaryExpressionSyntax>()
            .Select(expression => Assert.IsAssignableFrom<IMethodSymbol>(model.GetSymbolInfo(expression).Symbol).MetadataName)
            .ToArray();
        Assert.Equal(new[] { "op_CheckedAddition", "op_Addition" }, selected);
    }
}
