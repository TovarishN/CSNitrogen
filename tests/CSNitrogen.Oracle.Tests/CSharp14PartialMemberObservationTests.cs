using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14PartialMemberObservationTests
{
    [Theory]
    [InlineData("partial class C { partial event System.Action E,F; partial event System.Action E { add {} remove {} } partial event System.Action F { add {} remove {} } }", "PartialEventModifier")]
    [InlineData("partial interface C { partial event System.Action E; partial event System.Action E { add {} remove {} } }", "PartialEventModifier")]
    [InlineData("partial class C { partial event System.Action E; extern partial event System.Action E; }", "PartialEventModifier")]
    [InlineData("partial class C(int x) { public partial C(); public partial C() : this(0) {} }", "PartialConstructorModifier")]
    [InlineData("partial class C { partial C(); extern partial C(); }", "PartialConstructorModifier")]
    public void Typed_modifier_spans_match_Roslyn(string source, string modifierKind)
    {
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.DoesNotContain(compiler.GetDiagnostics(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        var modifiers = compiler.SyntaxTrees.Single().GetRoot().DescendantNodes()
            .SelectMany(node => node switch
            {
                ConstructorDeclarationSyntax constructor => constructor.Modifiers,
                EventDeclarationSyntax custom => custom.Modifiers,
                EventFieldDeclarationSyntax field => field.Modifiers,
                _ => default,
            })
            .Where(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
            .Select(modifier => (modifier.Span.Start, modifier.Span.Length));
        var older = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Contains(older.GetDiagnostics(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var tree = document.Tree;
        var parsed = Enumerable.Range(0, tree.NodeCount)
            .Where(node => tree.Language!.GetKindName(tree.Kind(node)) == modifierKind)
            .Select(node => (tree.Span(node).Start, tree.Span(node).Length));
        Assert.NotEmpty(parsed);
        Assert.Equal(modifiers, parsed);
    }

    [Theory]
    [InlineData("partial", true)]
    [InlineData("@partial", false)]
    [InlineData("p\\u0061rtial", false)]
    public void Constructor_disambiguation_matches_Roslyn(string spelling, bool constructor)
    {
        string source = $"class partial {{}} partial class C {{ {spelling} F() => new partial(); }}";
        foreach (var (version, profile) in new[] { (LanguageVersion.CSharp13, "CSharp13"), (LanguageVersion.CSharp14, "CSharp14") })
        {
            bool expected = version == LanguageVersion.CSharp14 && constructor;
            var roslyn = Oracle.Compile(source, version).SyntaxTrees.Single().GetRoot();
            Assert.Equal(expected, roslyn.DescendantNodes().OfType<ConstructorDeclarationSyntax>().Any());
            using var document = CSharpParser.Parse(new(source, profile, "test.cs", []));
            Assert.Equal(!expected, document.Accepted);
            var tree = document.Tree;
            Assert.Equal(expected, Enumerable.Range(0, tree.NodeCount)
                .Any(node => tree.Language!.GetKindName(tree.Kind(node)) == "ConstructorDeclaration"));
        }
    }

    [Theory]
    [InlineData("partial class C { public partial C() : base(); public partial C() {} }", "CS9280")]
    [InlineData("partial class C { partial event System.Action E = null; partial event System.Action E { add {} remove {} } }", "CS9279")]
    [InlineData("partial class C { partial event System.Action E; extern partial event System.Action E { add {} remove {} } }", "CS0179")]
    public void Local_declaration_errors_are_observed_by_both_parsers(string source, string diagnosticId)
    {
        var compiler = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.Contains(compiler.GetDiagnostics(), diagnostic => diagnostic.Id == diagnosticId);
        using var document = CSharpParser.Parse(new(source, "CSharp14", "test.cs", []));
        Assert.False(document.Accepted);
        Assert.Contains(document.Issues, issue => issue.Category == IssueCategory.Syntax);
    }
}
