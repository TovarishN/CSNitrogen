using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

public class ModernIteratorContextTests
{
    [Theory]
    [InlineData("IEnumerable<int> M(){yield return 1;return;}")]
    [InlineData("async IAsyncEnumerable<int> M(){yield return 1;return;}")]
    [InlineData("IEnumerable<int> M(){try{yield return 1;}catch{}}")]
    [InlineData("IEnumerable<int> M(){try{}catch{yield return 1;}}")]
    [InlineData("IEnumerable<int> M(){try{}finally{yield break;}}")]
    [InlineData("void M(){IEnumerable<int> L(){yield return 1;return;}}")]
    [InlineData("void M(){IEnumerable<int> L(ref int x){yield return x;}}")]
    [InlineData("void M(){IEnumerable<int> L(out int x){x=1;yield return x;}}")]
    [InlineData("C(){yield break;}")]
    [InlineData("event D E { add {yield break;} remove {} }")]
    public void The_iterator_owns_its_return_and_yield_restrictions(string member)
    {
        using var parsed = Parse("class C{ " + member + " }", "CSharp8");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2022");
    }

    [Theory]
    [InlineData("IEnumerable<int> M(){try{}catch{yield break;}}")]
    [InlineData("IEnumerable<int> M(){try{yield break;}catch{}}")]
    [InlineData("IEnumerable<int> M(){try{yield return 1;}finally{Cleanup();}}")]
    [InlineData("IEnumerable<int> M(){try{}finally{IEnumerable<int> L(){yield return 1;}} yield break;}")]
    [InlineData("IEnumerable<int> M(){void L(){unsafe {} return;} yield return 1;}")]
    [InlineData("IEnumerable<int> M(){void L(){D f=()=>{unsafe {int* p=null;}};} yield return 1;}")]
    [InlineData("IEnumerable<int> M(){object f=()=>{return 1;};yield return 1;}")]
    [InlineData("void M(){IEnumerable<int> L(){yield return 1;} return;}")]
    public void Iterator_boundaries_preserve_valid_nested_functions_and_yield_break(string member)
    {
        using var parsed = Parse("class C{ " + member + " }", "CSharp8");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Theory]
    [InlineData("IEnumerable<int> M(){unsafe {} yield return 1;}")]
    [InlineData("IEnumerable<int> M(){unsafe {yield break;}}")]
    [InlineData("unsafe IEnumerable<int> M(){yield return 1;}")]
    [InlineData("void M(){unsafe IEnumerable<int> L(){yield return 1;}}")]
    [InlineData("void M(){static async unsafe IAsyncEnumerable<int> L(){yield return 1;}}")]
    [InlineData("IEnumerable<int> M(){D f=()=>{unsafe {int* p=null;}};yield return 1;}")]
    [InlineData("IEnumerable<int> M(){D f=delegate(){unsafe {int* p=null;}};yield return 1;}")]
    public void Unsafe_iterator_portions_start_in_csharp13(string member)
    {
        string source = "class C{ " + member + " }";
        using var prior = Parse(source, "CSharp12");
        using var current = Parse(source, "CSharp13");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Fact]
    public void Yield_return_cannot_suspend_inside_an_unsafe_block()
    {
        using var parsed = Parse("class C { IEnumerable<int> M(){unsafe {yield return 1;}} }", "CSharp14");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2022");
    }

    [Fact]
    public void An_unsafe_modifier_does_not_make_the_csharp13_iterator_body_unsafe()
    {
        const string source = "unsafe class C { unsafe async IAsyncEnumerable<int> M(){await F();yield return 1;} }";
        using var parsed = Parse(source, "CSharp13");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Fact]
    public void A_nested_async_local_function_inherits_the_safe_iterator_body()
    {
        const string source = "unsafe class C { IEnumerable<int> M(){async Task L(){await F();} yield return 1;} }";
        using var prior = Parse(source, "CSharp12");
        using var current = Parse(source, "CSharp13");
        Assert.Contains(prior.Issues, issue => issue.Code == "CSN2050");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("unsafe async Task M(){await F();}")]
    [InlineData("unsafe async IAsyncEnumerable<int> M(){unsafe {await F();}yield return 1;}")]
    public void Await_is_still_checked_inside_actual_unsafe_contexts(string member)
    {
        using var parsed = Parse("class C{ " + member + " }", "CSharp13");
        Assert.Contains(parsed.Issues, issue => issue.Code == "CSN2050");
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "iterator-body.cs", []));
}
