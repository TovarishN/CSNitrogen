using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp73StructProseReviewTests
{
    [Theory]
    [InlineData("readonly struct S { readonly int field; public int Value => field; }", "readonly")]
    [InlineData("readonly ref partial struct S<T> where T : struct {}", "readonly,ref,partial")]
    [InlineData("ref struct S { System.Span<int> values; }", "ref")]
    [InlineData("readonly struct S { public int Value { get { return 0; } set {} } }", "readonly")]
    [InlineData("readonly struct S { public static event System.Action Changed; }", "readonly")]
    public void Struct_declarations_preserve_modifier_order(string source, string modifiers)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => StructDeclarationNode.Is(tree, index));
        var actualModifiers = StructDeclarationNode.Create(tree, node).Modifiers;
        var expectedModifiers = modifiers.Split(',');
        Assert.Equal(expectedModifiers.Length, actualModifiers.Count);
        for (int i = 0; i < actualModifiers.Count; i++)
            Assert.Equal(expectedModifiers[i], tree.GetText(actualModifiers[i].Index).ToString());
        Assert.Empty(Errors(source));
    }

    [Fact]
    public void Both_reject_an_interface_list_on_a_ref_struct_in_csharp73()
    {
        const string source = "interface I {} ref struct S : I {}";
        using var parsed = Parse(source);

        Assert.False(parsed.Accepted);
        var issue = Assert.Single(parsed.Issues, issue => issue.Code == "CSN2011");
        Assert.Equal(": I", source.Substring(issue.Span.Start, issue.Span.Length));
        Assert.NotEmpty(Errors(source));
    }

    [Theory]
    [InlineData("readonly struct S { public int Field; }", "CSN2095", "CS8340", "Field")]
    [InlineData("readonly ref struct S { int first, second; }", "CSN2095", "CS8340", "first,second")]
    [InlineData("unsafe readonly struct S { public fixed int Buffer[4]; }", "CSN2095", "CS8340", "Buffer")]
    [InlineData("readonly struct S { public int Property { get; private set; } }", "CSN2096", "CS8341", "Property")]
    [InlineData("readonly struct S { public event System.Action First, Second; }", "CSN2097", "CS8342", "First,Second")]
    public void Readonly_struct_member_diagnostics_point_to_each_declaration(
        string source, string parserCode, string compilerCode, string names)
    {
        using var parsed = Parse(source);

        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerCode);
        Assert.False(parsed.Accepted);
        Assert.Equal(names.Split(','), parsed.Issues.Where(issue => issue.Code == parserCode)
            .Select(issue => source.Substring(issue.Span.Start, issue.Span.Length)));
    }

    [Theory]
    [InlineData("readonly struct S { static int field; public static int Property { get; set; } }")]
    [InlineData("readonly struct S { public int Property { get; } }")]
    [InlineData("readonly struct S { public event System.Action Changed { add {} remove {} } }")]
    [InlineData("readonly struct S { struct Nested { int field; } }")]
    [InlineData("readonly struct S { int Method() { int local = 1; return local; } }")]
    [InlineData("struct S { public int Field; public int Property { get; set; } public event System.Action Changed; }")]
    public void Valid_members_in_and_around_readonly_structs_compile(string source)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Empty(Errors(source));
    }

    [Theory]
    [InlineData("ref struct S {} struct Holder { S field; }", "CS8345")]
    [InlineData("ref struct S {} class C { S[] M() => null; }", "CS0611")]
    [InlineData("ref struct S {} class C { object M(S value) => value; }", "CS0029")]
    [InlineData("ref struct S {} class C { System.Collections.Generic.List<S> M() => null; }", "CS9244")]
    [InlineData("class C { System.Span<int> M() { System.Span<int> s = stackalloc int[1]; return s; } }", "CS8352")]
    public void Current_trees_preserve_syntax_for_struct_restrictions(string source, string compilerError)
    {
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Contains(Errors(source), diagnostic => diagnostic.Id == compilerError);
    }

    [Fact]
    public void A_span_parameter_can_be_returned_in_csharp73()
    {
        const string source = "class C { System.Span<int> M(System.Span<int> s) { return s; } }";
        using var parsed = Parse(source);

        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Empty(Errors(source));
    }

    private static ParseDocument Parse(string source) =>
        CSharpParser.Parse(new(source, "CSharp7_3", "struct-prose-review.cs", []));

    private static IEnumerable<Diagnostic> Errors(string source) =>
        Oracle.Observe(source, LanguageVersion.CSharp7_3).CompilationDiagnostics
            .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
}
