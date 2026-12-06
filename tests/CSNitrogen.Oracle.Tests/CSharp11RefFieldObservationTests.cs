using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11RefFieldObservationTests
{
    [Theory]
    [InlineData("ref struct S { public ref int F, G; }")]
    [InlineData("ref struct S { public readonly ref int F; }")]
    [InlineData("ref struct S { public ref readonly int F; }")]
    [InlineData("readonly ref struct S { public readonly ref readonly int F; }")]
    [InlineData("ref struct S { public required ref readonly int F; }")]
    [InlineData("ref struct S { static int X; public ref int F = ref X, G; public S() {} }")]
    [InlineData("ref struct S { static int X, Y; public ref readonly int F = ref (true ? ref X : ref Y); public S() {} }")]
    [InlineData("partial struct S { public ref int F; } ref partial struct S {}")]
    [InlineData("ref partial struct S { static int X; public ref int F = ref X; } partial struct S { public S() {} }")]
    public void Ref_fields_compile_from_csharp11(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8936");
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var field = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<FieldDeclarationSyntax>(),
            declaration => declaration.Declaration.Type is RefTypeSyntax);
        Assert.True(Assert.IsType<RefTypeSyntax>(field.Declaration.Type).RefKeyword.IsKind(SyntaxKind.RefKeyword));
    }

    [Theory]
    [InlineData("new S { F = ref x }")]
    [InlineData("new() { V = 1, F = ref x, }")]
    [InlineData("new S { F = ref x, [0] = 1 }")]
    [InlineData("s with { F = ref x }")]
    [InlineData("s with { V = 1, F = ref x, }")]
    public void Object_and_with_initializers_can_assign_a_ref_field(string expression)
    {
        string source = "ref struct S { public ref int F; public int V; public int this[int i] { set {} } " +
            $"static S Make(S s, ref int x) => {expression}; }}";
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var assignment = Assert.Single(after.Tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>(),
            declaration => declaration.Right is RefExpressionSyntax);
        Assert.Equal("F", assignment.Left.ToString());
    }

    [Fact]
    public void Consumer_initializers_require_csharp11_even_if_a_ref_field_is_imported()
    {
        var provider = Oracle.Compile("public ref struct S { public ref int F; }", LanguageVersion.CSharp11);
        using var image = new MemoryStream();
        var emitted = provider.Emit(image);
        Assert.True(emitted.Success, string.Join(" | ", emitted.Diagnostics));
        var reference = MetadataReference.CreateFromImage(image.ToArray());

        foreach (string expression in new[] { "new S { F = ref x }", "s with { F = ref x }" })
        {
            string source = $"public class Consumer {{ public S Make(S s, ref int x) => {expression}; }}";
            var before = Oracle.Compile(source, LanguageVersion.CSharp10).AddReferences(reference);
            Assert.Contains(before.GetDiagnostics(), d => d.Id == "CS8936");
            var current = Oracle.Compile(source, LanguageVersion.CSharp11).AddReferences(reference);
            Assert.DoesNotContain(current.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        }
    }

    [Theory]
    [InlineData("struct S { public ref int F; }", "CS9059")]
    [InlineData("ref struct S { public static ref int F; }", "CS0106")]
    [InlineData("readonly ref struct S { public ref readonly int F; }", "CS8340")]
    [InlineData("ref struct S { static int X; public ref int F = ref X; }", "CS8983")]
    [InlineData("ref struct S { public required readonly ref int F; }", "CS9034")]
    [InlineData("ref struct S { public ref System.Span<int> F; }", "CS9050")]
    [InlineData("ref struct S { public ref int F; public S(int p) { F = ref p; } }", "CS8374")]
    [InlineData("ref struct S { public readonly ref int F; public S(ref int p) { F = ref p; } public void Reassign(ref int p) { F = ref p; } }", "CS0191")]
    [InlineData("ref struct S { public ref readonly int F; public S(ref int p) { F = ref p; } public void Assign() { F = 0; } }", "CS8331")]
    public void Roslyn_identifies_invalid_owners_initialization_and_ref_binding(string source, string diagnostic)
    {
        var result = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Contains(result.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }
}
