using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10LambdaSyntaxObservationTests
{
    [Theory]
    [InlineData("System.Func<int> f = [A] () => 1;")]
    [InlineData("System.Func<int,int> f = [return:A][A] (x) => x;")]
    [InlineData("System.Func<int,int,int> f = ([A] x, y) => x;")]
    [InlineData("System.Func<int,int,int> f = (int x, [A][A] int y) => x;")]
    [InlineData("System.Func<short> f = short () => 1;")]
    [InlineData("System.Action<int> f = void (x) => {};")]
    [InlineData("System.Func<(int,int)> f = (int,int) () => (1,2);")]
    [InlineData("Ref f = ref int (ref int x) => ref x;")]
    [InlineData("RefReadonly f = ref readonly int () => ref field;")]
    [InlineData("RefReadonly f = ref readonly int () => throw new System.Exception();")]
    [InlineData("System.Func<int,int> f = [A] static int ([A] int x) => x;")]
    [InlineData("System.Func<System.Threading.Tasks.Task<int>> f = async System.Threading.Tasks.Task<int> () => await F();")]
    [InlineData("System.Func<System.Threading.Tasks.Task<int>> f = [A] static async System.Threading.Tasks.Task<int> () => await F();")]
    [InlineData("System.Func<System.Threading.Tasks.Task<int>> f = async static System.Threading.Tasks.Task<int> () => await F();")]
    [InlineData("System.Func<var,var> f = @var (var x) => x;")]
    [InlineData("object f = true ? ref int (ref int x) => ref x : ref int (ref int x) => ref x;")]
    [InlineData("object f = Accept(ref int (ref int x) => ref x);")]
    public void Lambda_header_additions_compile_from_csharp10(string statement)
    {
        var prior = Observe(statement, LanguageVersion.CSharp9);
        var current = Observe(statement, LanguageVersion.CSharp10);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes().OfType<ParenthesizedLambdaExpressionSyntax>(),
            lambda => lambda.ReturnType is not null || lambda.AttributeLists.Count > 0 ||
                lambda.ParameterList.Parameters.Any(parameter => parameter.AttributeLists.Count > 0));
    }

    [Theory]
    [InlineData("System.Func<int,int> f = [A] x => x;")]
    [InlineData("System.Func<int,int> f = [A] static x => x;")]
    [InlineData("System.Func<int,int> f = var (int x) => x;")]
    [InlineData("System.Func<int> f = [A] delegate { return 1; };")]
    [InlineData("System.Func<int,int> f = delegate ([A] int x) { return x; };")]
    [InlineData("System.Func<int,int,int> f = ([A] int x, y) => x;")]
    [InlineData("object f = async async () => 1;")]
    [InlineData("object f = static async async () => 1;")]
    [InlineData("object f = [A] async async () => 1;")]
    public void Invalid_lambda_header_forms_report_compiler_errors(string statement)
    {
        var current = Observe(statement, LanguageVersion.CSharp10);
        Assert.Contains(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("async ref int () => throw new System.Exception()", "CS1073")]
    [InlineData("int () => ref field", "CS8149")]
    [InlineData("int () => { return ref field; }", "CS8149")]
    [InlineData("ref int () => field", "CS8150")]
    [InlineData("ref int () => { return field; }", "CS8150")]
    public void The_explicit_ref_return_mode_is_checked(string expression, string diagnostic)
    {
        string source = $"class C {{ static int field; void M() {{ var f = {expression}; }} }}";
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic);
    }

    [Theory]
    [InlineData("new C { [A] () => 1 }", false)]
    [InlineData("new C { () => 1, [A] () => 2 }", false)]
    [InlineData("new C { ([A] () => 1) }", true)]
    [InlineData("new C { X = [A] () => 1 }", true)]
    public void The_initializer_context_controls_the_bracket_interpretation(string expression, bool valid)
    {
        string source = $"class C {{ object M() => {expression}; }}";
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp10));
        Assert.Equal(valid, !tree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error));
    }

    private static Observation Observe(string statement, LanguageVersion version)
    {
        const string prefix = "[System.AttributeUsage(System.AttributeTargets.All, AllowMultiple = true)] class A : System.Attribute {} " +
            "class var {} delegate ref int Ref(ref int x); delegate ref readonly int RefReadonly(); " +
            "class C { static int field; static object Accept(Ref f) => f; static System.Threading.Tasks.Task<int> F() => System.Threading.Tasks.Task.FromResult(1); ";
        return Oracle.Observe(prefix + $"void M() {{ {statement} }} }}", version);
    }
}
