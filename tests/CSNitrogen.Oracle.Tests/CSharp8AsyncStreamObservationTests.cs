using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8AsyncStreamObservationTests
{
    [Theory]
    [InlineData("async Task M(IAsyncEnumerable<int> stream){ await foreach(var x in stream) {} }")]
    [InlineData("async Task M(IAsyncEnumerable<(int,int)> stream){ await foreach(var (x,y) in stream) {} }")]
    [InlineData("async Task M(IAsyncEnumerable<(int,int)> stream){ await foreach((_,_) in stream) {} }")]
    [InlineData("async IAsyncEnumerable<int> M(){ await Task.Yield(); yield return 1; }")]
    [InlineData("async IAsyncEnumerator<int> M(){ await Task.Yield(); yield break; }")]
    [InlineData("void M(){ async IAsyncEnumerable<int> Local(){ await Task.Yield(); yield return 1; } }")]
    public void Async_streams_compile_from_csharp8(string member)
    {
        string source = "using System.Collections.Generic; using System.Threading.Tasks; class C { " + member + " }";
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        Assert.DoesNotContain(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics,
            d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Async_anonymous_functions_do_not_become_iterators()
    {
        const string source = "class C { void M(){ System.Func<System.Threading.Tasks.Task> f=async()=>{ yield return 1; }; } }";
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == "CS1621");
    }
}
