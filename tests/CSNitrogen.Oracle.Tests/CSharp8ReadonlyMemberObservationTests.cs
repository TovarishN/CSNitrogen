using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8ReadonlyMemberObservationTests
{
    [Theory]
    [InlineData("struct S { readonly int M() => 0; }")]
    [InlineData("struct S { readonly int P { get; } }")]
    [InlineData("struct S { public int P { get => 0; private readonly set {} } }")]
    [InlineData("struct S { public int P { get => 0; readonly private set {} } }")]
    [InlineData("struct S { int this[int i] { readonly get => i; set {} } }")]
    [InlineData("struct S { readonly event System.Action E { add {} remove {} } }")]
    [InlineData("interface I { int P {get;set;} } struct S : I { int I.P { readonly get => 0; set {} } }")]
    public void Readonly_member_and_accessor_forms_compile_from_csharp8(string source)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics, d => d.Id == "CS8370");
        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var keyword = Assert.Single(current.Tree.GetRoot().DescendantTokens(), t => t.IsKind(SyntaxKind.ReadOnlyKeyword));
        Assert.True(keyword.Parent is AccessorDeclarationSyntax or MemberDeclarationSyntax);
    }

    [Theory]
    [InlineData("struct S { static readonly int M() => 0; }", "CS8657")]
    [InlineData("struct S { protected readonly int M() => 0; }", "CS0666")]
    [InlineData("struct S { public int P { get => 0; readonly protected set {} } }", "CS0666")]
    [InlineData("struct S { readonly class C {} }", "CS0106")]
    [InlineData("struct S { readonly delegate int M(); }", "CS0106")]
    [InlineData("unsafe struct S { readonly fixed int mat[5]; }", "CS0106")]
    [InlineData("struct S { readonly event System.Action E; }", "CS8662")]
    [InlineData("struct S { int P { readonly get => 0; } }", "CS8664")]
    [InlineData("struct S { int P { readonly get => 0; readonly set {} } }", "CS8661")]
    [InlineData("struct S { readonly int P { readonly get => 0; set {} } }", "CS8660")]
    [InlineData("struct S { int P { get; readonly set; } }", "CS8658")]
    [InlineData("struct S { readonly int P { get; set; } }", "CS8659")]
    public void Readonly_modifier_restrictions_have_compiler_witnesses(string source, string diagnostic)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == diagnostic);
    }
}
