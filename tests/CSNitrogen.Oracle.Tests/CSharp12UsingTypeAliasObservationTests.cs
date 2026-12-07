using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp12UsingTypeAliasObservationTests
{
    [Theory]
    [InlineData("using N = int;")]
    [InlineData("using N = int?;")]
    [InlineData("using N = nint?;")]
    [InlineData("using N = nuint?;")]
    [InlineData("using N = (int X, int Y);")]
    [InlineData("using \\u004e = (int, int);")]
    [InlineData("using N = string?[];")]
    [InlineData("using unsafe N = int*;")]
    [InlineData("using unsafe N = delegate*<int, void>;")]
    [InlineData("using unsafe N = System.String;")]
    [InlineData("using unsafe N = System.Collections.Generic.List<int*[]>;")]
    [InlineData("using static unsafe System.Collections.Generic.List<int*[]>;")]
    [InlineData("using static unsafe System.Math;")]
    [InlineData("global using N = int[];")]
    [InlineData("namespace X { using @file = int[]; }")]
    [InlineData("namespace X; using N = int[];")]
    public void Typed_directives_match_roslyn_spans(string source)
    {
        Assert.Contains(Compile(source, LanguageVersion.CSharp11).GetDiagnostics(), diagnostic => diagnostic.Id == "CS9058");
        var oracle = Compile(source, LanguageVersion.CSharp12);
        Assert.DoesNotContain(oracle.GetDiagnostics(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var expected = Assert.Single(oracle.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType<UsingDirectiveSyntax>());
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        var tree = candidate.Tree;
        var indices = Enumerable.Range(0, tree.NodeCount);
        if (expected.Alias is { } expectedAlias)
        {
            var index = Assert.Single(indices, node => UsingTypeAliasUsingDirectiveItem.Is(tree, node));
            var alias = UsingTypeAliasUsingDirectiveItem.Create(tree, index);
            ParameterShapeAssert.Span(expectedAlias.Name.Span, alias.Alias.Span);
            ParameterShapeAssert.Span(expected.NamespaceOrType.Span, alias.Target.Span);
            Assert.Equal(expected.UnsafeKeyword.RawKind != 0, alias.Unsafe.HasValue);
            if (alias.Unsafe.HasValue) ParameterShapeAssert.Span(expected.UnsafeKeyword.Span, alias.Unsafe.Value.Span);
        }
        else
        {
            var index = Assert.Single(indices, node => UnsafeStaticUsingUsingDirectiveItem.Is(tree, node));
            var import = UnsafeStaticUsingUsingDirectiveItem.Create(tree, index);
            var nameEnd = import.NameExtension.HasValue ? import.NameExtension.Value.Span.End : import.Name.Span.End;
            Assert.Equal((expected.NamespaceOrType.Span.Start, expected.NamespaceOrType.Span.End),
                (import.Name.Span.Start, nameEnd));
            ParameterShapeAssert.Span(expected.UnsafeKeyword.Span, import.Unsafe.Span);
        }
    }

    [Theory]
    [InlineData("using N = int*;", "CS0214")]
    [InlineData("using N = delegate*<int, void>;", "CS0214")]
    [InlineData("using N = string?;", "CS9132")]
    [InlineData("using N = string[]?;", "CS9132")]
    [InlineData("using unsafe System;", "CS9131")]
    [InlineData("using unsafe static System.Math;", "CS9133")]
    [InlineData("using N = ref int;", "CS9130")]
    [InlineData("using N = void;", "CS1547")]
    [InlineData("using file = int;", "CS9056")]
    [InlineData("using required = int;", "CS9029")]
    [InlineData("using scoped = int;", "CS9062")]
    [InlineData("using System; global using N = int;", "CS8915")]
    [InlineData("namespace X { global using N = int; }", "CS8914")]
    public void Invalid_directives_agree_with_roslyn(string source, string diagnosticId)
    {
        Assert.Contains(Compile(source, LanguageVersion.CSharp12).GetDiagnostics(),
            diagnostic => diagnostic.Id == diagnosticId && diagnostic.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.False(candidate.Accepted);
    }

    [Theory]
    [InlineData("using N = System.Collections.Generic.List<int*[]>;")]
    [InlineData("using static System.Collections.Generic.List<int*[]>;")]
    public void Named_directives_retain_their_node_when_csharp12_requires_unsafe(string source)
    {
        Assert.DoesNotContain(Compile(source, LanguageVersion.CSharp11).GetDiagnostics(),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Contains(Compile(source, LanguageVersion.CSharp12).GetDiagnostics(),
            diagnostic => diagnostic.Id == "CS0214");
        using var prior = CSharpParser.Parse(new(source, "CSharp11", "using-aliases.cs", []));
        using var candidate = Parse(source);
        Assert.True(prior.Accepted);
        Assert.False(candidate.Accepted);
        Assert.Contains(candidate.Issues, issue => issue.Code == "CSN2012");
        Assert.True(UsingDirectiveNode.Is(candidate.Tree, candidate.Root.Usings[0].Index));
    }

    [Fact]
    public void Nullable_contextual_type_names_can_bind_to_value_types()
    {
        const string source = "namespace N { using D = dynamic?; struct dynamic {} }";
        Assert.DoesNotContain(Compile(source, LanguageVersion.CSharp12).GetDiagnostics(),
            diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted);
    }

    [Fact]
    public void Escaped_identifier_starting_with_using_remains_a_top_level_assignment()
    {
        const string source = @"using static C; using\u004e = (x, y);
class C { public static (int, int) usingN; public const int x = 1, y = 2; }";
        var oracle = Oracle.Compile(source, LanguageVersion.CSharp12)
            .WithOptions(new CSharpCompilationOptions(OutputKind.ConsoleApplication));
        Assert.DoesNotContain(oracle.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        using var candidate = Parse(source);
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        Assert.Equal(1, candidate.Root.Usings.Count);
        Assert.True(TopLevelStatementSequenceNamespaceMember.Is(candidate.Tree, candidate.Root.Members[0].Index));
    }

    private static CSharpCompilation Compile(string source, LanguageVersion version) =>
        Oracle.Compile(source, version).WithOptions(new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

    private static ParseDocument Parse(string source) => CSharpParser.Parse(new(source, "CSharp12", "using-aliases.cs", []));
}
