using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class ModernIteratorContextObservationTests
{
    [Theory]
    [InlineData("IEnumerable<int> M(){yield return 1;return;}", "CS1622")]
    [InlineData("async IAsyncEnumerable<int> M(){yield return 1;return;}", "CS1622")]
    [InlineData("IEnumerable<int> M(){try{yield return 1;}catch{}}", "CS1626")]
    [InlineData("IEnumerable<int> M(){try{}catch{yield return 1;}}", "CS1631")]
    [InlineData("IEnumerable<int> M(){try{}finally{yield break;}}", "CS1625")]
    public void Iterator_ownership_errors_persist_across_later_versions(string member, string diagnostic)
    {
        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.CSharp13 })
            Assert.Contains(Observe(member, version).CompilationDiagnostics, d => d.Id == diagnostic);
    }

    [Theory]
    [InlineData("IEnumerable<int> M(){unsafe {} yield return 1;}")]
    [InlineData("IEnumerable<int> M(){unsafe {yield break;}}")]
    [InlineData("unsafe IEnumerable<int> M(){yield return 1;}")]
    [InlineData("unsafe async IAsyncEnumerable<int> M(){await Task.Yield();yield return 1;}")]
    [InlineData("unsafe IEnumerable<int> M(){async Task L(){await Task.Yield();} yield return 1;}")]
    [InlineData("IEnumerable<int> M(){System.Action f=()=>{unsafe {int* p=null;}};yield return 1;}")]
    [InlineData("IEnumerable<int> M(){System.Action f=delegate(){unsafe {int* p=null;}};yield return 1;}")]
    public void Unsafe_iterator_portions_compile_from_csharp13(string member)
    {
        Assert.Contains(Observe(member, LanguageVersion.CSharp12).CompilationDiagnostics, d => d.Id == "CS9202");
        Assert.DoesNotContain(Observe(member, LanguageVersion.CSharp13).CompilationDiagnostics,
            d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Yield_return_stays_prohibited_in_an_explicit_unsafe_block()
    {
        Assert.Contains(Observe("IEnumerable<int> M(){unsafe {yield return 1;}}", LanguageVersion.CSharp13)
            .CompilationDiagnostics, d => d.Id == "CS9238");
    }

    private static Observation Observe(string member, LanguageVersion version) =>
        Oracle.Observe("using System.Collections.Generic; using System.Threading.Tasks; class C { " + member + " }", version);
}
