using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

/// <summary>
/// The <c>scan(LocalFunctionName)</c> test of <c>LocalFunctions.ngr</c> rejects statements where no
/// name followed by <c>(</c> or <c>&lt;</c> comes after a return type, <c>scan(VariableName)</c> of
/// <c>Statements.ngr</c> those where no name followed by <c>= ; ,</c> does, and <c>scan(FixedKeyword)</c>
/// rejects members without <c>fixed</c>. Both must accept every header the grammars accept.
/// </summary>
public class LocalFunctionScanTests
{
    [Theory]
    [InlineData("int F() => 1;")]
    [InlineData("void F<T>() where T : new() { }")]
    [InlineData("static int F(int x) => x;")]
    [InlineData("static (int, int) F() => (1, 2);")]
    [InlineData("(int a, string b) F() => default;")]
    [InlineData("(int, int)? F() => null;")]
    [InlineData("async System.Threading.Tasks.Task F() { await G(); }")]
    [InlineData("static async System.Threading.Tasks.Task<(int, int)> F() => default;")]
    [InlineData("ref int F(ref int x) => ref x;")]
    [InlineData("ref readonly int F(in int x) => ref x;")]
    [InlineData("static ref (int, int) F(ref (int, int) x) => ref x;")]
    [InlineData("System.Collections.Generic.List<System.Func<int>> F() => null;")]
    [InlineData("System.Collections.Generic.Dictionary<int, (string a, int b)> F() => null;")]
    [InlineData("int[] F() => null;")]
    [InlineData("int[,][] F() => null;")]
    [InlineData("int? F() => null;")]
    [InlineData("unsafe int* F() => null;")]
    [InlineData("unsafe delegate*<int, void> F() => null;")]
    [InlineData("global::System.Int32 F() => 0;")]
    [InlineData("@return F() => null;")]
    [InlineData("static extern int F();")]
    [InlineData("int /* c */ F /* d */ () => 1;")]
    [InlineData("int F() => 1;")]
    [InlineData("in\\u0074 F() => 1;")]
    [InlineData("A<B>.C F() => null;")]
    public void Local_function_headers_still_parse_as_local_functions(string statement)
    {
        using var parsed = Parse(statement);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(1, Count(parsed, "LocalFunctionStatement"));
    }

    [Theory]
    [InlineData("G();")]
    [InlineData("a.B(c);")]
    [InlineData("a.B<int>(c => { return c; });")]
    [InlineData("var x = G();")]
    [InlineData("int x = 1, y;")]
    [InlineData("var (a, b) = (1, 2);")]
    [InlineData("return;")]
    [InlineData("throw new System.Exception();")]
    [InlineData("if (a) G();")]
    [InlineData("x++;")]
    [InlineData("(a as B).C();")]
    [InlineData("a?.B();")]
    [InlineData("a[0] = G();")]
    [InlineData("using (var d = G()) { }")]
    [InlineData("System.Collections.Generic.List<int> items = new();")]
    public void Statements_without_a_local_function_header_are_not_local_functions(string statement)
    {
        using var parsed = Parse(statement);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(0, Count(parsed, "LocalFunctionStatement"));
    }

    [Theory]
    [InlineData("CSharp7")]
    [InlineData("CSharp9")]
    [InlineData("CSharp15")]
    public void Every_profile_with_local_functions_applies_the_scan(string profile)
    {
        using var function = Parse("int F(int x) => x;", profile);
        Assert.True(function.Accepted, string.Join(" | ", function.Issues));
        Assert.Equal(1, Count(function, "LocalFunctionStatement"));
        using var call = Parse("F(1);", profile);
        Assert.True(call.Accepted, string.Join(" | ", call.Issues));
        Assert.Equal(0, Count(call, "LocalFunctionStatement"));
    }

    [Theory]
    [InlineData("int x;")]
    [InlineData("int x = 1, y;")]
    [InlineData("var x = G();")]
    [InlineData("System.Collections.Generic.List<int> items = new();")]
    [InlineData("System.Collections.Generic.Dictionary<int, (string a, int b)> map = null;")]
    [InlineData("(int, int) pair = (1, 2);")]
    [InlineData("(int a, string b)? pair = null;")]
    [InlineData("int[,][] grid = null;")]
    [InlineData("int? n = null;")]
    [InlineData("unsafe { int* p = null; }")]
    [InlineData("unsafe { delegate*<int, void> f = null; }")]
    [InlineData("global::System.Int32 n = 0;")]
    [InlineData("@return value = null;")]
    [InlineData("A<B>.C value = null;")]
    [InlineData("int /* c */ x /* d */ = 1;")]
    [InlineData("int\u2000x = 1;")]
    [InlineData("in\\u0074 x = 1;")]
    public void Variable_declarations_still_parse_as_declarations(string statement)
    {
        using var parsed = Parse(statement);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(1, Count(parsed, "VariableDeclaration"));
    }

    [Theory]
    [InlineData("G();")]
    [InlineData("a.B(c);")]
    [InlineData("x = 1;")]
    [InlineData("a.b = c;")]
    [InlineData("a[0] = G();")]
    [InlineData("x++;")]
    [InlineData("return;")]
    [InlineData("throw new System.Exception();")]
    [InlineData("var (a, b) = (1, 2);")]
    [InlineData("(a, b) = (1, 2);")]
    [InlineData("if (a) G();")]
    public void Statements_without_a_declared_name_are_not_declarations(string statement)
    {
        using var parsed = Parse(statement);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(0, Count(parsed, "VariableDeclaration"));
    }

    [Theory]
    [InlineData("CSharp1")]
    [InlineData("CSharp3")]
    [InlineData("CSharp15")]
    public void Every_profile_applies_the_variable_scan(string profile)
    {
        using var declaration = Parse("int x = 1;", profile);
        Assert.True(declaration.Accepted, string.Join(" | ", declaration.Issues));
        Assert.Equal(1, Count(declaration, "VariableDeclaration"));
        using var call = Parse("G(1);", profile);
        Assert.True(call.Accepted, string.Join(" | ", call.Issues));
        Assert.Equal(0, Count(call, "VariableDeclaration"));
    }

    [Theory]
    [InlineData("fixed int B[4];", 1)]
    [InlineData("public fixed byte B[16];", 1)]
    [InlineData("[A(\"]\")] internal unsafe fixed char B[8], D[2];", 1)]
    [InlineData("public int X;", 0)]
    [InlineData("public int fixedCount;", 0)]
    [InlineData("public void M() { }", 0)]
    public void Fixed_buffers_still_parse_and_other_members_skip_them(string member, int expected)
    {
        using var parsed = CSharpParser.Parse(new($"unsafe struct S {{ {member} }}", "CSharp15", "fixed-scan.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(expected, Count(parsed, "FixedBufferMember"));
    }

    private static ParseDocument Parse(string statement, string profile = "CSharp15") =>
        CSharpParser.Parse(new($"class C {{ void M() {{ {statement} }} }}", profile, "local-function-scan.cs", []));

    /// <summary>The number of nodes whose kind name ends with <paramref name="kind"/>, the name without its module.</summary>
    private static int Count(ParseDocument parsed, string kind)
    {
        var tree = parsed.Tree;
        return Enumerable.Range(0, tree.NodeCount).Count(node =>
            tree.Language!.GetKindName(tree.Kind(node)) is { } name
            && (name == kind || name.EndsWith("." + kind, StringComparison.Ordinal)));
    }
}
