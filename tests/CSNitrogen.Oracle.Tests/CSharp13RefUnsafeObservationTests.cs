using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp13RefUnsafeObservationTests
{
    private const string Prefix = "using System; using System.Collections.Generic; using System.Threading.Tasks; ";

    [Theory]
    [InlineData("class C { async Task M(){int x=0;ref int y=ref x;y++;await Task.Yield();} }", null)]
    [InlineData("class C { async Task M(){int x=0;ref int y=ref x;await Task.Yield();y++;} }", "CS9217")]
    [InlineData("class C { IEnumerable<int> M(){int x=0;ref int y=ref x;y++;yield return x;} }", null)]
    [InlineData("class C { IEnumerable<int> M(){int x=0;ref int y=ref x;yield return x;y++;} }", "CS9217")]
    [InlineData("class C { IEnumerable<int> M(){int x=0;unsafe{int* p=&x;}yield return 1;} }", "CS9239")]
    [InlineData("class C { static int x; IEnumerable<int> M(){unsafe{fixed(int* p=&x){}}yield return 1;} }", null)]
    public void Ref_liveness_and_address_target_identity_are_checked_by_the_compiler(string declaration, string? error)
    {
        string source = Prefix + declaration;
        Assert.Contains(EmitErrors(source, LanguageVersion.CSharp12), issue => issue.Id == "CS9202");
        var current = EmitErrors(source, LanguageVersion.CSharp13);
        if (error is null) Assert.Empty(current);
        else Assert.Equal(error, Assert.Single(current).Id);

        using var parsed = CSharpParser.Parse(new(source, "CSharp13", "ref-unsafe.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Theory]
    [InlineData("unsafe class C { IEnumerable<int> M(){int* p=null;yield return 1;} }", "CS0214")]
    [InlineData("unsafe class C { IEnumerable<int> M(){void F(){int* p=null;}yield return 1;} }", "CS0214")]
    [InlineData("class C { unsafe IEnumerable<int> this[int* p]{get{yield break;}} }", "CS1637")]
    [InlineData("class C { unsafe async Task M(int* p){} }", "CS4005")]
    public void Explicit_pointer_errors_match_the_compiler_boundary(string declaration, string diagnostic)
    {
        string source = Prefix + declaration;
        Assert.Contains(EmitErrors(source, LanguageVersion.CSharp13), issue => issue.Id == diagnostic);
        using var parsed = CSharpParser.Parse(new(source, "CSharp13", "ref-unsafe.cs", []));
        Assert.False(parsed.Accepted);
    }

    [Fact]
    public void The_typed_await_ref_foreach_span_matches_roslyn()
    {
        const string source = Prefix + """
            class E
            {
                int n;
                public E GetAsyncEnumerator() => this;
                public ValueTask<bool> MoveNextAsync() => default;
                public ref int Current => ref n;
            }
            class C { async Task M(E e){ await foreach(ref int x in e) x++; } }
            """;
        Assert.Contains(EmitErrors(source, LanguageVersion.CSharp12), issue => issue.Id == "CS9202");
        Assert.Empty(EmitErrors(source, LanguageVersion.CSharp13));
        var syntax = Oracle.Compile(source, LanguageVersion.CSharp13).SyntaxTrees.Single();
        var expected = Assert.Single(syntax.GetRoot().DescendantNodes().OfType<ForEachStatementSyntax>());
        var type = Assert.IsType<RefTypeSyntax>(expected.Type);

        using var parsed = CSharpParser.Parse(new(source, "CSharp13", "ref-unsafe.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        var index = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            node => AwaitReferenceForeachStatementEmbeddedStatementExtension.Is(tree, node));
        var actual = AwaitReferenceForeachStatementEmbeddedStatementExtension.Create(tree, index);
        ParameterShapeAssert.Span(expected.Span, actual.Span);
        ParameterShapeAssert.Span(expected.AwaitKeyword.Span, actual.Await.Span);
        ParameterShapeAssert.Span(type.RefKeyword.Span, actual.Value.Ref.Span);
        ParameterShapeAssert.Span(expected.Identifier.Span, actual.Value.Name.Span);
    }

    private static Diagnostic[] EmitErrors(string source, LanguageVersion version)
    {
        using var output = new MemoryStream();
        return Oracle.Compile(source, version).Emit(output).Diagnostics.Where(issue => issue.Severity == DiagnosticSeverity.Error).ToArray();
    }
}
