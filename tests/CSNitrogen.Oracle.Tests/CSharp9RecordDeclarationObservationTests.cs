using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9RecordDeclarationObservationTests
{
    [Theory]
    [InlineData("record R;", "R")]
    [InlineData("public sealed record R { public int Value { get; init; } };", "R")]
    [InlineData("namespace N { public partial record R(int Value); public partial record R {} }", "R")]
    [InlineData("record R<T>(T Item) where T : class;", "R")]
    [InlineData("interface I {} record Base(int Value); record R(int Value) : Base(Value), I;", "R")]
    [InlineData("interface I {} interface J {} record R : I, J;", "R")]
    [InlineData("class C { private record R(string Name = \"M\", params int[] Values); }", "R")]
    [InlineData("interface I { private record R(int Value); }", "R")]
    [InlineData("record Outer { record R; }", "R")]
    [InlineData("System.Console.WriteLine(0); record R;", "R", true)]
    [InlineData("System.Console.WriteLine(0); record R() {}", "R", true)]
    [InlineData("[System.Obsolete] record R() {}", "R")]
    [InlineData("record R([property: System.Obsolete] string Value);", "R")]
    [InlineData("partial record R { public partial int M(); public partial int M() => 1; }", "R")]
    [InlineData("struct S { record R { int P { get; } = 1; } }", "R")]
    [InlineData("interface I { record R(int Value); }", "R")]
    public void Record_declarations_compile_from_csharp9(string source, string name, bool topLevel = false)
    {
        var output = topLevel ? OutputKind.ConsoleApplication : OutputKind.DynamicallyLinkedLibrary;
        var prior = Oracle.Observe(source, LanguageVersion.CSharp8, output);
        var current = Oracle.Observe(source, LanguageVersion.CSharp9, output);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes().OfType<RecordDeclarationSyntax>(), n => n.Identifier.ValueText == name);
    }

    [Theory]
    [InlineData("record Base(int Value); record Derived : Base(1);")]
    [InlineData("record R(ref int X);")]
    [InlineData("record R(out int X);")]
    [InlineData("record R(this int X);")]
    [InlineData("static record R;")]
    [InlineData("abstract sealed record R;")]
    [InlineData("public private record R;")]
    [InlineData("namespace N { private record R; }")]
    [InlineData("namespace N { new record R; }")]
    [InlineData("interface I<T> { record R<out U>; }")]
    [InlineData("unsafe record R { async System.Threading.Tasks.Task M() { await System.Threading.Tasks.Task.Delay(1); } }")]
    [InlineData("class record {} class C { record value = new record(); }")]
    [InlineData("record x = new record(); class record {}")]
    [InlineData("record Local() => new record(); class record {}")]
    public void The_compiler_rejects_source_local_record_restrictions(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.Contains(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Inheritance_compatibility_requires_type_binding()
    {
        const string source = "class Base {} record R : Base;";
        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "record-binding.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS8864");
    }
}
