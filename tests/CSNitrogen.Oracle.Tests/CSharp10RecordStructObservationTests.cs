using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10RecordStructObservationTests
{
    [Theory]
    [InlineData("record struct R;", true)]
    [InlineData("record struct R() {};", true)]
    [InlineData("public readonly partial record struct R<T>(T X) where T : class;", true)]
    [InlineData("interface I { private readonly partial record struct R(int X); }", true)]
    [InlineData("record struct R(int X) : System.IComparable<R> { public int CompareTo(R other) => 0; }", true)]
    [InlineData("record struct R(int X) { int Y = 1; public int Z { get; set; } = 1; }", true)]
    [InlineData("record struct R(int X) { public R() : this(0) {} }", true)]
    [InlineData("record struct R { public R() {} }", true)]
    [InlineData("record struct R(int X) { public readonly int M() => X; }", true)]
    [InlineData("record struct R(in int X, params int[] Y);", true)]
    [InlineData("record class R(int X);", false)]
    [InlineData("partial record class R(int X); partial record class R {}", false)]
    public void Explicit_record_kinds_compile_from_csharp10(string source, bool recordStruct)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp9);
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes().OfType<RecordDeclarationSyntax>(), declaration =>
            declaration.IsKind(recordStruct ? SyntaxKind.RecordStructDeclaration : SyntaxKind.RecordDeclaration) &&
            declaration.ClassOrStructKeyword.IsKind(recordStruct ? SyntaxKind.StructKeyword : SyntaxKind.ClassKeyword));
    }

    [Theory]
    [InlineData("ref record struct R;", "CS0106")]
    [InlineData("abstract record struct R;", "CS0106")]
    [InlineData("sealed record struct R;", "CS0106")]
    [InlineData("readonly record class R;", "CS0106")]
    [InlineData("record struct R(ref int X);", "CS0631")]
    [InlineData("record struct R(int X) : System.ValueType(X);", "CS8861")]
    [InlineData("record struct R(int X) { ~R() {} }", "CS0575")]
    [InlineData("record struct R { private R() {} }", "CS8958")]
    [InlineData("record struct R { public R(int x) : base() {} }", "CS0522")]
    [InlineData("record struct R(int X) { public R() { X = 0; } }", "CS8862")]
    [InlineData("record struct R(int X) { public R() : this() {} }", "CS0516")]
    [InlineData("record struct R(int X) { public virtual int M() => X; }", "CS0106")]
    [InlineData("record struct R { protected class T {} }", "CS0666")]
    [InlineData("record struct R { public int P { get; internal /* keep */ protected set; } }", "CS0666")]
    [InlineData("record struct R { unsafe fixed int F[1]; }", "CS8908")]
    [InlineData("record struct R(int X) { protected int M() => X; }", "CS0666")]
    public void Invalid_record_struct_forms_report_compiler_errors(string source, string diagnostic)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void The_interface_list_requires_type_binding()
    {
        var current = Oracle.Observe("class B {} record struct R : B;", LanguageVersion.CSharp10);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS0527");
    }
}
