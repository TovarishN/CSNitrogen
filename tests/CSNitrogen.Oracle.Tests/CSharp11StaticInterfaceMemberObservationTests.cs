using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11StaticInterfaceMemberObservationTests
{
    [Theory]
    [InlineData("interface I { static abstract void M(); }")]
    [InlineData("interface I { static extern virtual void M(); }")]
    [InlineData("interface I { private static sealed void M() {} }")]
    [InlineData("interface I { static abstract int P { get; protected set; } }")]
    [InlineData("interface I { static virtual int P { get; private set; } = 1; }")]
    [InlineData("interface I { static abstract event System.Action A, B; }")]
    [InlineData("interface I { static virtual event System.Action E { add {} remove {} } }")]
    [InlineData("interface I<T> where T:I<T> { static abstract bool operator ==(T x,T y); static abstract bool operator !=(T x,T y); }")]
    [InlineData("interface I<T> where T:I<T> { static extern virtual explicit operator int(T x); }")]
    [InlineData("interface I { static virtual void M() {} } interface J:I { static abstract void I.M(); }")]
    [InlineData("interface I { static abstract int P {get;set;} } interface J:I { static int I.P {get;set;} = 1; }")]
    [InlineData("interface I<T> where T:I<T> { static virtual explicit operator int(T x)=>0; } interface J<T>:I<T> where T:J<T> { static abstract explicit I<T>.operator int(T x); }")]
    [InlineData("interface I { static virtual event System.Action E; } interface J:I { static abstract event System.Action I.E; }")]
    [InlineData("interface I<T> where T:I<T> { static abstract T operator +(T x,T y=default); static abstract explicit operator int(T x=default); }")]
    public void Static_interface_member_forms_compile_from_csharp11(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id is "CS8703" or "CS8936");
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("interface I { private static abstract void M(); }", "CS0621")]
    [InlineData("interface I { static abstract void M() {} }", "CS0500")]
    [InlineData("interface I { static virtual void M(); }", "CS0501")]
    [InlineData("interface I { static sealed int F = 1; }", "CS0106")]
    [InlineData("interface I { static abstract int P { get; init; } }", "CS8856")]
    [InlineData("interface I { static abstract event System.Action E = null; }", "CS0074")]
    [InlineData("interface I<T> where T:I<T> { static explicit operator int(T x)=>0; }", "CS0567")]
    [InlineData("interface I { static abstract void M(); } interface J:I { static sealed void I.M() {} }", "CS0106")]
    [InlineData("interface I { static abstract void M(); } class C:I { public static void I.M() {} }", "CS0106")]
    [InlineData("interface I { static abstract event System.Action E; } interface J:I { static event System.Action I.E; }", "CS0071")]
    public void Roslyn_identifies_invalid_modifiers_and_bodies(string source, string diagnostic)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Qualified_checked_and_unchecked_operators_implement_distinct_contracts()
    {
        const string source = """
            namespace N {
                public interface I<T> where T:I<T>
                {
                    static abstract T operator +(T x,T y);
                    static abstract T operator checked +(T x,T y);
                    static abstract explicit operator int(T x);
                    static abstract explicit operator checked int(T x);
                }
            }
            struct S : N.I<S>
            {
                static S global::N.I<S>.operator +(S x,S y)=>x;
                static S N.I<S>.operator checked +(S x,S y)=>x;
                static explicit N.I<S>.operator int(S x)=>0;
                static explicit N.I<S>.operator checked int(S x)=>0;
            }
            """;
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp11);
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var root = compilation.SyntaxTrees.Single().GetRoot();
        Assert.Equal(2, root.DescendantNodes().OfType<OperatorDeclarationSyntax>().Count(n => n.ExplicitInterfaceSpecifier is not null));
        Assert.Equal(2, root.DescendantNodes().OfType<ConversionOperatorDeclarationSyntax>().Count(n => n.ExplicitInterfaceSpecifier is not null));

        var type = compilation.GetTypeByMetadataName("S")!;
        var contract = Assert.Single(type.Interfaces);
        foreach (var member in contract.GetMembers().OfType<IMethodSymbol>())
        {
            var implementation = Assert.IsAssignableFrom<IMethodSymbol>(type.FindImplementationForInterfaceMember(member));
            var implemented = Assert.Single(implementation.ExplicitInterfaceImplementations);
            Assert.Equal(member.MetadataName, implemented.MetadataName);
        }
    }

    [Fact]
    public void The_compiler_resolves_constrained_static_dispatch()
    {
        const string source = """
            interface I<T> where T : I<T> { static abstract T Zero { get; } static abstract T operator +(T x, T y); }
            struct S : I<S>
            {
                public static S Zero => default;
                public static S operator +(S x, S y) => x;
            }
            class C { static T AddToZero<T>(T value) where T : I<T> => T.Zero + value; }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp11);
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var tree = compilation.SyntaxTrees.Single();
        var model = compilation.GetSemanticModel(tree);
        var expression = Assert.Single(tree.GetRoot().DescendantNodes().OfType<BinaryExpressionSyntax>());
        var resolved = Assert.IsAssignableFrom<IMethodSymbol>(model.GetSymbolInfo(expression).Symbol);
        Assert.True(resolved.IsAbstract);
        Assert.Equal("op_Addition", resolved.MetadataName);
    }
}
