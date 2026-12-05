using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10LambdaSyntaxTests
{
    [Theory]
    [InlineData("[A] () => 1")]
    [InlineData("new C { ([A] () => 1) }")]
    [InlineData("new C { X = [A] () => 1 }")]
    [InlineData("true ? [A] () => 1 : () => 2")]
    [InlineData("[return:A][A] (x) => x")]
    [InlineData("([A] x, y) => x")]
    [InlineData("(int x, [A][B] int y) => x")]
    [InlineData("short () => 1")]
    [InlineData("void (x) => {}")]
    [InlineData("(int,int) () => (1,2)")]
    [InlineData("ref int (ref int x) => ref x")]
    [InlineData("ref readonly int () => ref field")]
    [InlineData("ref int () => throw new System.Exception()")]
    [InlineData("ref int () => { throw new System.Exception(); }")]
    [InlineData("true ? ref int (ref int x) => ref x : ref int (ref int x) => ref x")]
    [InlineData("F(ref int (ref int x) => ref x)")]
    [InlineData("[A] static int ([A] int x) => x")]
    [InlineData("async System.Threading.Tasks.Task<int> () => await F()")]
    [InlineData("[A] static async System.Threading.Tasks.Task<int> () => await F()")]
    [InlineData("async static System.Threading.Tasks.Task<int> () => await F()")]
    [InlineData("@var (var x) => x")]
    public void Lambda_header_additions_start_in_csharp10(string expression)
    {
        using var prior = Parse(expression, "CSharp9");
        Assert.False(prior.Accepted);
        using var current = Parse(expression, "CSharp10");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("[A] x => x")]
    [InlineData("new C { [A] () => 1 }")]
    [InlineData("new C { () => 1, [A] () => 2 }")]
    [InlineData("[A] static x => x")]
    [InlineData("short x => 1")]
    [InlineData("var (int x) => x")]
    [InlineData("ref var (ref int x) => ref x")]
    [InlineData("[A] delegate { return 1; }")]
    [InlineData("delegate ([A] int x) { return x; }")]
    [InlineData("([A] int x, y) => x")]
    [InlineData("async async () => 1")]
    [InlineData("static async async () => 1")]
    [InlineData("[A] async async () => 1")]
    [InlineData("async ref int () => throw new System.Exception()")]
    [InlineData("int () => ref field")]
    [InlineData("int () => { return ref field; }")]
    [InlineData("ref int () => field")]
    [InlineData("ref int () => { return field; }")]
    public void Invalid_lambda_header_forms_report_diagnostics(string expression)
    {
        using var current = Parse(expression, "CSharp10");
        Assert.False(current.Accepted);
        Assert.NotEmpty(current.Issues);
    }

    [Fact]
    public void The_static_lambda_preserves_typed_attributes_parameters_and_return_type()
    {
        const string expression = "[A] static int ([B] int x) => x";
        using var parsed = Parse(expression, "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => StaticLambdaExpressionExpression.Is(tree, index));
        var lambda = StaticLambdaExpressionExpression.Create(tree, n);
        Assert.Equal("[A]", tree.GetText(lambda.Attributes.Value.Index).ToString());
        var result = ExplicitLambdaReturnTypeLambdaReturnType.Create(tree, lambda.Return.Value.Index);
        Assert.Equal("int", tree.GetText(result.Type.Index).ToString());
        Assert.False(result.Ref.HasValue);
        Assert.Equal("([B] int x)", tree.GetText(lambda.Parameters.Index).ToString());
        Assert.Equal("x", tree.GetText(lambda.Body.Index).ToString());
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), index => AttributedExplicitParameterNode.Is(tree, index));
    }

    [Fact]
    public void Ref_is_part_of_the_lambda_return_type_in_an_argument()
    {
        using var parsed = Parse("F(ref int (ref int x) => ref x)", "CSharp10");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int argument = Assert.Single(nodes, n => ArgumentNode.Is(tree, n));
        Assert.False(ArgumentNode.Create(tree, argument).Mode.HasValue);
        int n = Assert.Single(nodes, index => LambdaExpressionExpression.Is(tree, index));
        var result = LambdaExpressionExpression.Create(tree, n).Return.Value;
        Assert.True(ExplicitLambdaReturnTypeLambdaReturnType.Create(tree, result.Index).Ref.HasValue);
    }

    [Theory]
    [InlineData("return ref int (ref int x) => ref x;")]
    [InlineData("return o = ref int (ref int x) => ref x;")]
    public void Ref_typed_lambdas_parse_as_values_in_statements(string statement)
    {
        string source = $"class C {{ object M() {{ object o; {statement} }} }}";
        using var parsed = CSharpParser.Parse(new(source, "CSharp10", "lambda-statements.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void The_module_composes_over_csharp9()
    {
        const string source = "class C { object M() => [A] int ([B] int x) => x; }";
        var builder = CSharp9Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp9Composition.Start);
        using var current = builder.Add(ExtendedLambdaHeadersModule.Instance).Build().Parse(source, CSharp9Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp10").Profile);
        Assert.Contains("csharp10.lambda-headers", profile.Features);
        Assert.DoesNotContain("csharp-10.0.lambda-improvements", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string expression, string profile) =>
        CSharpParser.Parse(new($"class C {{ object M() => {expression}; }}", profile, "lambda-headers.cs", []));
}
