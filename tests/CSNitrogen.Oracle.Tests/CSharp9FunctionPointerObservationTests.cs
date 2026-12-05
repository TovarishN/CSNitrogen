using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9FunctionPointerObservationTests
{
    [Theory]
    [InlineData("unsafe class C { delegate*<void> P; }")]
    [InlineData("unsafe class C { delegate* managed<int, void> P; }")]
    [InlineData("unsafe class C { delegate* unmanaged<void> P; }")]
    [InlineData("unsafe class C { delegate* unmanaged[Cdecl, SuppressGCTransition]<int, int> P; }")]
    [InlineData("unsafe class C { delegate*<ref int, out int, in int, ref readonly int> P; }")]
    [InlineData("unsafe class C { delegate*<delegate*<void>, void*> P; }")]
    [InlineData("unsafe class C { delegate*<void>* P; delegate*<void>[] Array; }")]
    [InlineData("unsafe class C { delegate*<void> M(void* p) => (delegate*<void>)p; }")]
    [InlineData("unsafe class C { delegate*<void>* M(void* p) => (delegate*<void>*)p; }")]
    [InlineData("unsafe class C { delegate*<void>[] M(object p) => (delegate*<void>[])p; }")]
    [InlineData("unsafe class C { int M() => sizeof(delegate*<int, void>); }")]
    [InlineData("unsafe class C { void M() { delegate*<void>* p = stackalloc delegate*<void>[2]; } }")]
    [InlineData("class C { static int F(int x) => x + 1; unsafe int M(int x) { delegate*<int, int> p = &F; return p(x); } }")]
    [InlineData("unsafe class C { System.Type M() => typeof(delegate*<void>); }")]
    [InlineData("unsafe class C { void M(delegate*<void>[] a) { fixed (delegate*<void>* p = a) { } } }")]
    [InlineData("unsafe class C { delegate /*gap*/ * < int, void > P; }")]
    [InlineData("unsafe class C { delegate*<void>[] M() => new delegate*<void>[5]; }")]
    [InlineData("unsafe class C { delegate*<void>[]? M() => (delegate*<void>[]?)null; }")]
    [InlineData("unsafe class C { int M() => sizeof(delegate*<void>[]?); }")]
    [InlineData("unsafe static class E { public static int M(this delegate*<void>[] p) => p.Length; }")]
    [InlineData("unsafe class C { bool M(object x) => x is delegate*<void>[] p; }")]
    [InlineData("class ref\\u0049nt {} class in\\u0056alue {} class out\\u0056alue {} unsafe class C { delegate*<ref\\u0049nt, in\\u0056alue, out\\u0056alue, void> P; }")]
    [InlineData("class void\\u0046oo {} class readonly\\u0050ayload {} unsafe class C { delegate*<ref void\\u0046oo> P; delegate*<ref readonly\\u0050ayload> Q; }")]
    public void Function_pointer_forms_compile_from_csharp9(string source)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8);
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8400");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes(), n => n is FunctionPointerTypeSyntax);
    }

    [Fact]
    public void The_compiler_uses_the_last_slot_as_the_return_type()
    {
        const string source = "unsafe class C { delegate* unmanaged[Cdecl, SuppressGCTransition]<in int, out long, ref readonly int> P; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var signature = Assert.Single(current.Tree.GetRoot().DescendantNodes().OfType<FunctionPointerTypeSyntax>());
        Assert.Equal("unmanaged[Cdecl, SuppressGCTransition]", signature.CallingConvention?.ToString());
        Assert.Collection(signature.ParameterList.Parameters,
            slot => Assert.Equal("in int", slot.ToString()),
            slot => Assert.Equal("out long", slot.ToString()),
            slot => Assert.Equal("ref readonly int", slot.ToString()));
    }

    [Theory]
    [InlineData("class C { delegate*<void> P; }")]
    [InlineData("unsafe class C { delegate* unmanaged[Missing]<void> P; }")]
    [InlineData("unsafe class C { System.Collections.Generic.List<delegate*<void>> P; }")]
    [InlineData("unsafe class C { void F() {} void M() { delegate*<void> p = &F; } }")]
    public void Type_and_method_group_binding_are_compiler_checks(string source)
    {
        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "function-pointer-binding.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }
    [Theory]
    [InlineData("unsafe class C { bool M(object x) => x is delegate*<void> p; }", "CS8521")]
    [InlineData("unsafe class C { bool M(object x) => x switch { delegate*<void> => true, _ => false }; }", "CS8521")]
    [InlineData("unsafe static class E { public static void M(this delegate*<void> p) {} }", "CS1103")]
    [InlineData("unsafe class C { void M<T>() where T : delegate*<void> {} }", "CS0706")]
    [InlineData("unsafe class C { void M() { static extern async System.Threading.Tasks.Task F(delegate*<void> p); } }", "CS4005")]
    public void Bare_function_pointer_types_share_ordinary_pointer_restrictions(string source, string code)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(current.CompilationDiagnostics,
            d => d.Id == code && d.Severity == DiagnosticSeverity.Error);
    }

}
