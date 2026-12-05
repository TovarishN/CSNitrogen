using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9PartialMethodObservationTests
{
    [Theory]
    [InlineData("partial class C { public partial int M(); public partial int M() => 1; }")]
    [InlineData("partial class C { internal partial bool M(out int x); internal partial bool M(out int x) { x = 1; return true; } }")]
    [InlineData("partial struct S { private partial void M(); private partial void M() {} }")]
    [InlineData("partial class C { protected virtual partial int M(); protected virtual partial int M() => 1; }")]
    [InlineData("class B { public virtual int M() => 0; } partial class C : B { public override partial int M(); public override partial int M() => 1; }")]
    [InlineData("partial class C { static int field; private static partial ref int M(); private static partial ref int M() { return ref field; } }")]
    [InlineData("partial interface I { private partial int M(); private partial int M() => 1; }")]
    [InlineData("partial interface I { public new partial int M(); public new partial int M() => 1; }")]
    [InlineData("partial interface I { public virtual partial int M(); public virtual partial int M() => 1; }")]
    [InlineData("partial struct S { private readonly partial void M(); private readonly partial void M() {} }")]
    [InlineData("partial class C { private protected partial void M(); private protected partial void M() {} }")]
    [InlineData("partial class C { public static partial int M(); [System.Runtime.InteropServices.DllImport(\"test\")] public static extern partial int M(); }")]
    public void Expanded_partial_methods_compile_from_csharp9(string source)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8);
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(prior.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8400");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.True(prior.Tree.GetRoot().IsEquivalentTo(current.Tree.GetRoot()));
        Assert.Equal(2, current.Tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Count(method => method.Modifiers.Any(SyntaxKind.PartialKeyword)));
    }

    [Theory]
    [InlineData("partial class C { private partial int M(); }", "CS8795")]
    [InlineData("partial class C { private partial int M() => 1; }", "CS0759")]
    [InlineData("partial class C { public partial int M(); internal partial int M() => 1; }", "CS8799")]
    [InlineData("partial class C { partial int M(); }", "CS8796")]
    [InlineData("partial class C { partial void M(out int x); }", "CS8797")]
    [InlineData("partial class C { virtual partial void M(); }", "CS8798")]
    [InlineData("abstract partial class C { public abstract partial int M(); }", "CS0750")]
    [InlineData("interface I { int M(); } partial class C : I { partial int I.M(); }", "CS0754")]
    public void The_compiler_checks_accessibility_and_pairing(string source, string code)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == code && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void A_historical_signature_can_still_omit_its_implementation()
    {
        var current = Oracle.Observe("partial class C { partial void M(); void N() => M(); }", LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }
}
