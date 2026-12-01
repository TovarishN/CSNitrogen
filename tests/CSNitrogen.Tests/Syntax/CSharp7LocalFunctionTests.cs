using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp7LocalFunctionTests
{
    [Theory]
    [InlineData("class C { int M(){int L(int n)=>n+1;return L(1);} }")]
    [InlineData("class C { int M(){int L<T>(T n) where T:class { return 1; } return L(\"x\");} }")]
    [InlineData("class C { int M(){label: int L(){int N()=>1;return N();}return L();} }")]
    [InlineData("class C { int M(){unsafe int L(int* p)=>*p;return 0;} }")]
    [InlineData("class C { int M(){async Task<int> L()=>await F();return 0;} }")]
    [InlineData("class C { async Task<int> M(){int L(){int await=1;return await;}return L()+await F();} }")]
    [InlineData("class C { async Task<int> M(){int L(int await)=>await;return L(1)+await F();} }")]
    [InlineData("class C { async Task<int> M(){int L<await>(await x)=>1;return L(1)+await F();} }")]
    [InlineData("class C { public static C operator +(C left,C right){int L(int x=1)=>x;L();return left;} }")]
    [InlineData("class C { int M(){System.Collections.Generic.IEnumerable<int> L(){yield return 1;}return 0;} }")]
    [InlineData("class C { void M(){ void L()=>throw new E(); } }")]
    [InlineData("class C { void M(){ unsafe async Task L()=>F(); async unsafe Task N()=>F(); } }")]
    [InlineData("class C { void M(){ async L(){return null;} } }")]
    [InlineData("class C { void M(){ async Task<int> L(){try{return 1;}catch{return await F();}} } }")]
    public void Value_and_void_local_functions_start_at_csharp7(string source)
    {
        using var before = Parse(source, "CSharp6");
        using var after = Parse(source, "CSharp7");
        Assert.False(before.Accepted);
        Assert.True(after.Accepted, string.Join(" | ", after.Issues));
    }

    [Theory]
    [InlineData("class C { void M(){ int L(); } }")]
    [InlineData("class C { void M(){ if (true) int L()=>1; } }")]
    [InlineData("class C { void M(){ static int L()=>1; } }")]
    [InlineData("class C { void M(){ int L(int x) where T:class => 1; } }")]
    [InlineData("class C { void M(){ [A] int L()=>1; } }")]
    public void Unsupported_local_function_forms_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp7");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("class C { void M(){ async Task<int> L(ref int x)=>await F(); } }", "CSN2052")]
    [InlineData("class C { void M(){ async Task<int> L(int await)=>await F(); } }", "CSN2051")]
    [InlineData("class C { async Task<int> M(){ int await()=>1; return 0; } }", "CSN2051")]
    [InlineData("class C { void M(){ async unsafe Task<int> L()=>await F(); } }", "CSN2050")]
    [InlineData("class C { void M(){ unsafe async Task<int> L()=>await F(); } }", "CSN2050")]
    [InlineData("class C { void M(){ unsafe void L(){ async Task<int> N()=>await F(); } } }", "CSN2050")]
    [InlineData("class C { void M(){ async Task<int> L(){lock(this){return await F();}} } }", "CSN2050")]
    [InlineData("class C { void M(){ int L([A] int x)=>x; } }", "CSN2010")]
    [InlineData("class C { void M(){ int L<[A] T>(T x)=>1; } }", "CSN2010")]
    [InlineData("class C { void M(){ int L([A] params int[] x)=>1; } }", "CSN2010")]
    public void Source_local_restrictions_use_the_correct_owner(string source, string code)
    {
        using var parsed = Parse(source, "CSharp7");
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == code);
    }

    [Fact]
    public void A_synchronous_local_body_does_not_inherit_the_outer_await_context()
    {
        const string source = "class C { async Task<int> M(){int L(){int await=1;return await;}return L()+await F();} }";
        using var parsed = Parse(source, "CSharp7");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int local = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => SynchronousLocalFunctionLocalFunctionDeclaration.Is(tree, n));
        var function = SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree, local);
        Assert.Equal("L", function.Header.Name.ToString());
        int awaited = Assert.Single(Enumerable.Range(0, tree.NodeCount), n => AwaitExpressionExpression.Is(tree, n));
        Assert.True(tree.Span(awaited).Start > function.Body.Span.End);
    }

    [Fact]
    public void The_generic_header_retains_its_name_parameters_and_constraints()
    {
        const string source = "class C { void M(){ int L<T>(T x) where T:class => 1; } }";
        using var parsed = Parse(source, "CSharp14");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int local = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => SynchronousLocalFunctionLocalFunctionDeclaration.Is(tree, n));
        var function = SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree, local);
        Assert.Equal("L", function.Header.Name.ToString());
        var signature = GenericLocalFunctionSignatureNode.Create(tree, function.Header.Signature.Index);
        Assert.True(GenericLocalFunctionSignatureNode.Is(tree, signature.Index));
        Assert.Equal("(T x)", tree.GetText(signature.Parameters.Index).ToString());
        Assert.Equal("where T:class", tree.GetText(signature.Constraints.Value.Index).ToString());
    }

    [Fact]
    public void Local_body_modules_are_independently_selectable()
    {
        const string sync = "class C { void M(){ int L()=>1; } }";
        const string asyncLocal = "class C { void M(){ async Task<int> L()=>await F(); } }";
        const string unsafeLocal = "class C { void M(){ unsafe int L(int* p)=>*p; } }";
        var baseline = CSharp6Composition.CreateBuilder().Add(LocalFunctionsModule.Instance).Build();
        var asynchronous = CSharp6Composition.CreateBuilder().Add(LocalFunctionsModule.Instance).Add(AsyncLocalFunctionsModule.Instance).Build();
        var unsafeFunctions = CSharp6Composition.CreateBuilder().Add(LocalFunctionsModule.Instance).Add(UnsafeLocalFunctionsModule.Instance).Build();
        using var plain = baseline.Parse(sync, CSharp6Composition.Start);
        using var missingAsync = baseline.Parse(asyncLocal, CSharp6Composition.Start);
        using var missingUnsafe = baseline.Parse(unsafeLocal, CSharp6Composition.Start);
        using var asyncResult = asynchronous.Parse(asyncLocal, CSharp6Composition.Start);
        using var unsafeResult = unsafeFunctions.Parse(unsafeLocal, CSharp6Composition.Start);
        Assert.True(plain.Success && !plain.HasErrors);
        Assert.False(missingAsync.Success && !missingAsync.HasErrors);
        Assert.False(missingUnsafe.Success && !missingUnsafe.HasErrors);
        Assert.True(asyncResult.Success && !asyncResult.HasErrors);
        Assert.True(unsafeResult.Success && !unsafeResult.HasErrors);
        Assert.Contains("Grammars/LocalFunctions.ngr", ProfileResolver.Resolve("CSharp7").Profile!.Grammars);
        Assert.DoesNotContain("Grammars/LocalFunctions.ngr", ProfileResolver.Resolve("CSharp6").Profile!.Grammars);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "locals.cs", []));
}
