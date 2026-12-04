using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9StaticAnonymousFunctionObservationTests
{
    [Theory]
    [InlineData("class C { System.Func<int> M() => static () => 1; }")]
    [InlineData("class C { System.Func<int,int> M() => static async => async; }")]
    [InlineData("class C { System.Func<int> M() => static delegate() { return 1; }; }")]
    [InlineData("class C { System.Func<Task> M() => static async () => await Task.Yield(); }")]
    [InlineData("class C { System.Func<Task> M() => async static delegate { await Task.Yield(); }; }")]
    [InlineData("class C { System.Func<int,Task<int>> M() => async static async => async; }")]
    [InlineData("delegate int D(); class C { D M() => (D)static delegate { return 1; }; }")]
    [InlineData("delegate ref int D(); class C { static int x; D M() => static () => ref x; }")]
    public void Static_anonymous_functions_compile_from_csharp9(string declaration)
    {
        string source = "using System.Threading.Tasks; " + declaration;
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS8400");
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var function = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<AnonymousFunctionExpressionSyntax>());
        Assert.Contains(function.Modifiers, modifier => modifier.IsKind(SyntaxKind.StaticKeyword));
    }

    [Theory]
    [InlineData("static () => value", "int", "CS8820")]
    [InlineData("static delegate { return value; }", "int", "CS8820")]
    [InlineData("static () => nameof(value)", "string", null)]
    public void Captures_and_nameof_depend_on_binding(string function, string returnType, string? error)
    {
        string source = $"class C {{ System.Func<{returnType}> M(int value) => {function}; }}";
        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "static-capture.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var observed = Oracle.Observe(source, LanguageVersion.CSharp9);
        if (error is null)
            Assert.DoesNotContain(observed.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        else
            Assert.Contains(observed.CompilationDiagnostics, d => d.Id == error);
    }

    [Theory]
    [InlineData("delegate int D(); class C { D M() => (D)static () => 1; }")]
    [InlineData("class C { object M() => 1 + static () => 1; }")]
    [InlineData("class C { object M(object a) => a ?? static () => 1; }")]
    [InlineData("class C { object M() => !static () => true; }")]
    [InlineData("class C { object M() => (int)static () => 1; }")]
    public void A_static_lambda_requires_parentheses_as_an_operator_operand(string source)
    {
        var observed = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(observed.SyntaxDiagnostics, d => d.Id == "CS1525");
    }
}
