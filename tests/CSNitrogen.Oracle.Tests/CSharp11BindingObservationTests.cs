using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp11BindingObservationTests
{
    [Theory]
    [InlineData("[A<int>] class C {} sealed class AAttribute<T> : System.Attribute {}", "CS8936")]
    [InlineData("[global::N.Outer<int>.A<string>(1)] class C {} namespace N { class Outer<T> { public class AAttribute<U> : System.Attribute { public AAttribute(int x) {} } } }", "CS8936")]
    [InlineData("struct S { int First; int Second; public S(int value) { First = value; } }", "CS0171")]
    [InlineData("""class C { bool M(System.ReadOnlySpan<char> x) => x is "hi"; }""", "CS8936")]
    [InlineData("""class C { bool M(System.Span<char> x) => x is "hi"; }""", "CS8936")]
    [InlineData("struct S { public static S operator >>(S a, S b) => a; }", "CS8936")]
    public void The_source_parses_in_both_profiles_and_compilation_enforces_the_version(
        string source, string priorDiagnostic)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp10);
        var after = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(before.SyntaxDiagnostics);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.True(before.Tree.GetRoot().IsEquivalentTo(after.Tree.GetRoot()));
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == priorDiagnostic && d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        AssertParsesInBothProfiles(source);
    }

    [Theory]
    [InlineData("[A<dynamic>] class C {} class AAttribute<T> : System.Attribute {}", "CS8970")]
    [InlineData("class C<T> { [A<T>] void M() {} } class AAttribute<T> : System.Attribute {}", "CS8968")]
    [InlineData("class A : System.Attribute { public A(string n) {} } class C { [A(nameof(unknown))] void M(int value) {} }", "CS0103")]
    public void The_compiler_checks_annotation_types_and_name_lookup(string source, string diagnostic)
    {
        var observed = Oracle.Observe(source, LanguageVersion.CSharp11);
        Assert.Empty(observed.SyntaxDiagnostics);
        Assert.Contains(observed.CompilationDiagnostics, d => d.Id == diagnostic && d.Severity == DiagnosticSeverity.Error);
        AssertParsesInBothProfiles(source);
    }

    [Theory]
    [InlineData("[A(nameof(value))] void M(int value) {}", "value")]
    [InlineData("void M([A(nameof(value))] int value) {}", "value")]
    [InlineData("System.Func<int,int> M() => [A(nameof(x))] (int x) => x;", "x")]
    [InlineData("[A(nameof(T))] void M<T>() {}", "T")]
    public void Attribute_nameof_binds_in_the_annotated_declarations_scope(string member, string expected)
    {
        string source = $"class A : System.Attribute {{ public A(string n) {{}} }} class C {{ {member} }}";
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp11);
        var tree = compilation.SyntaxTrees.Single();
        Assert.Empty(tree.GetDiagnostics());
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var invocation = Assert.Single(tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>());
        var name = compilation.GetSemanticModel(tree).GetConstantValue(invocation);
        Assert.True(name.HasValue);
        Assert.Equal(expected, name.Value);
        AssertParsesInBothProfiles(source);
    }

    [Fact]
    public void Native_integer_spellings_have_the_same_compiler_type_symbols()
    {
        const string source = """
            class C
            {
                nint M(System.IntPtr x, nint y) => x + y;
                nuint N(System.UIntPtr x, nuint y) => x + y;
            }
            """;
        var compilation = Oracle.Compile(source, LanguageVersion.CSharp11);
        var tree = compilation.SyntaxTrees.Single();
        Assert.Empty(tree.GetDiagnostics());
        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        var model = compilation.GetSemanticModel(tree);
        foreach (var method in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
        {
            var parameters = method.ParameterList.Parameters;
            var expected = method.Identifier.ValueText == "M" ? SpecialType.System_IntPtr : SpecialType.System_UIntPtr;
            var frameworkType = model.GetTypeInfo(parameters[0].Type!).Type;
            var nativeType = model.GetTypeInfo(parameters[1].Type!).Type;
            Assert.Equal(expected, frameworkType?.SpecialType);
            Assert.True(SymbolEqualityComparer.Default.Equals(frameworkType, nativeType));
            Assert.True(SymbolEqualityComparer.Default.Equals(nativeType, model.GetTypeInfo(method.ExpressionBody!.Expression).Type));
        }
        AssertParsesInBothProfiles(source);
    }

    private static void AssertParsesInBothProfiles(string source)
    {
        foreach (string profile in new[] { "CSharp10", "CSharp11" })
        {
            using var document = CSharpParser.Parse(new(source, profile, "binding.cs", []));
            Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        }
    }
}
