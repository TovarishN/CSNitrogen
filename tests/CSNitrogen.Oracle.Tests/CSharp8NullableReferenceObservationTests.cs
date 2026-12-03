using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8NullableReferenceObservationTests
{
    [Theory]
    [InlineData("class C { string?[]?[]? value; }")]
    [InlineData("class C { object M(object value) => (string?[]?)value; }")]
    [InlineData("class C { object M() => new string?[1]; }")]
    [InlineData("class C { object M() => new string[]?[1]; }")]
    [InlineData("class C { object M() => new string[]?[] { null }; }")]
    [InlineData("class C { object M() => new string[]?[] { null }[0]; }")]
    [InlineData("class C { void M(params string[]? a) {} }")]
    [InlineData("unsafe class C { int M() => sizeof(string?) + sizeof(string[]?); }")]
    [InlineData("class C { object M() => typeof(string?[]); }")]
    [InlineData("class C<T> where T : class?, new() {}")]
    [InlineData("class B {} class C<T> where T : B? {}")]
    [InlineData("class C<T> where T : notnull {}")]
    [InlineData("class C { object M(object value) => value!; }")]
    [InlineData("class C { object M(object value) => value! != null; }")]
    [InlineData("class C { const int N = 2; bool M(int x) => x is N! + 1; }")]
    public void Nullable_reference_forms_compile_from_csharp8(string source)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("class C { object M(object o) => o!!; }", "CS8715")]
    [InlineData("class C { object M(object o) => (o!)!; }", "CS8715")]
    [InlineData("class C { object M(object o) => o! = null; }", "CS8598")]
    [InlineData("class C { object M() => typeof(string[]?); }", "CS8639")]
    [InlineData("class C : object? {}", "CS1521")]
    [InlineData("class C<T> where T : class?, notnull {}", "CS0449")]
    [InlineData("class C<T> where T : int? {}", "CS0701")]
    [InlineData("#nullable enable warnings annotations\nclass C {}", "CS1025")]
    [InlineData("#nullable enable /*comment*/\nclass C {}", "CS8668")]
    public void Invalid_nullable_forms_have_compiler_witnesses(string source, string diagnostic)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == diagnostic);
    }

    [Fact]
    public void Directive_targets_and_suppression_follow_authored_tokens()
    {
        const string source = "#nullable enable warnings\nclass C { object M(object value) => value!; }";
        var root = Oracle.Observe(source, LanguageVersion.CSharp8).Tree.GetRoot();
        var nullable = Assert.Single(root.DescendantTrivia(descendIntoTrivia: true)
            .Select(trivia => trivia.GetStructure()).OfType<NullableDirectiveTriviaSyntax>());
        Assert.Equal("enable", nullable.SettingToken.Text);
        Assert.Equal("warnings", nullable.TargetToken.Text);
        var suppression = Assert.Single(root.DescendantNodes().OfType<PostfixUnaryExpressionSyntax>());
        Assert.Equal(SyntaxKind.SuppressNullableWarningExpression, suppression.Kind());
        Assert.Equal("!", suppression.OperatorToken.Text);
    }
}
