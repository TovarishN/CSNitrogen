using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11RequiredMemberObservationTests
{
    [Theory]
    [InlineData("public class C { public required int A, B; }")]
    [InlineData("public struct S { required public int P { get; set; } }")]
    [InlineData("public record R { public required string Name { get; init; } }")]
    [InlineData("public record struct R { public required int Name { get; init; } }")]
    [InlineData("public ref struct S { public required int F; }")]
    [InlineData("public struct S { public required readonly int P { get => 1; set {} } }")]
    [InlineData("public abstract class C { public abstract required int P { get; init; } }")]
    [InlineData("public class C { public required volatile int F; }")]
    [InlineData("public readonly struct S { public required int P { get; init; } }")]
    [InlineData("public readonly struct S { public required int P { get => 1; set {} } }")]
    public void Required_members_compile_from_csharp11(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(current.SyntaxDiagnostics);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var modifier = Assert.Single(current.Tree.GetRoot().DescendantTokens(),
            token => token.IsKind(SyntaxKind.RequiredKeyword));
        var member = modifier.Parent;
        Assert.True(member is FieldDeclarationSyntax or PropertyDeclarationSyntax);
    }

    [Theory]
    [InlineData("class C { public required required int F; }", "CS1004")]
    [InlineData("class C { public static required int F; }", "CS0106")]
    [InlineData("class C { public required readonly int F; }", "CS9034")]
    [InlineData("class C { public required int P { get; } }", "CS9034")]
    [InlineData("class C { public required int P => 1; }", "CS9034")]
    [InlineData("interface I { required int P { get; set; } }", "CS0106")]
    [InlineData("interface I { int P { get; set; } } class C : I { required int I.P { get; set; } }", "CS0106")]
    [InlineData("class required {}", "CS9029")]
    [InlineData("class C<required> {}", "CS9029")]
    [InlineData("public class C { public required int P { get; private init; } }", "CS9032")]
    [InlineData("using required = System.Int32; class C {}", "CS9029")]
    [InlineData("global using required = System.Int32; class C {}", "CS9029")]
    [InlineData("static class C { public required int F; }", "CS0708")]
    [InlineData("readonly struct S { public required int F; }", "CS8340")]
    [InlineData("readonly struct S { public required int P { get; set; } }", "CS8341")]
    [InlineData("class C { public required virtual int F; }", "CS0106")]
    public void Roslyn_identifies_invalid_required_forms(string source, string diagnostic)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("class @required { public @required() {} } class C { public @required required; }")]
    [InlineData("class C { int required; int M(int required) => required; }")]
    [InlineData("namespace required { class T {} } class C { global::required.T M; }")]
    [InlineData("class @required {} class C { void M(required p) { required value = p; } }")]
    [InlineData("using @required = System.Int32; class C { @required F; }")]
    [InlineData("global using requ\\u0069red = System.Int32; class C { requ\\u0069red F; }")]
    public void Required_can_be_an_identifier_outside_modifier_and_type_declaration_positions(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(current.Tree.GetRoot().DescendantTokens(), token => token.IsKind(SyntaxKind.RequiredKeyword));
    }

    [Fact]
    public void Initializers_and_constructor_exemptions_are_compiler_checks()
    {
        const string source = """
            using System.Diagnostics.CodeAnalysis;
            public class Base { public required int X; }
            public class Derived : Base
            {
                public required int Y { get; init; }
                public Derived() {}
                [SetsRequiredMembers] public Derived(int value) { X = value; Y = value; }
                public static Derived Missing() => new Derived { X = 1 };
                public static Derived Complete() => new Derived { X = 1, Y = 2 };
                public static Derived Exempt() => new Derived(3);
            }
            """;
        var result = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(result.SyntaxDiagnostics);
        var error = Assert.Single(result.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Equal("CS9035", error.Id);
        Assert.Contains("Derived.Y", error.GetMessage());
    }
}
