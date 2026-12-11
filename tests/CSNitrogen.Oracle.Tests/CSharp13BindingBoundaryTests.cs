using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nitrogen;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp13BindingBoundaryTests
{
    [Theory]
    [InlineData("System.Threading.Lock", "gate", "CS9202", null)]
    [InlineData("System.Threading.Lock", "(object)gate", null, "CS9216")]
    [InlineData("object", "gate", null, null)]
    public void The_lock_target_type_controls_compiler_diagnostics(string parameterType, string target,
        string? priorError, string? warning)
    {
        string source = $"class C {{ void M({parameterType} gate) {{ lock ({target}) {{}} }} }}";
        var (before, after) = Compare(source);
        CheckErrors(before, priorError);
        CheckErrors(after, null);
        var warnings = after.GetDiagnostics().Where(item => item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Warning);
        if (warning is null) Assert.Empty(warnings);
        else Assert.Equal(warning, Assert.Single(warnings).Id);
    }

    [Fact]
    public void The_compiler_uses_overload_priority_during_candidate_selection()
    {
        const string source = """
            class C
            {
                [System.Runtime.CompilerServices.OverloadResolutionPriority(1)] static int M(object x) => 0;
                static int M(string x) => 1;
                int N() => M("s");
            }
            """;
        var (before, after) = Compare(source);
        CheckErrors(before, "CS9202");
        CheckErrors(after, null);
        Assert.Equal(SpecialType.System_String, SelectedParameterType(before).SpecialType);
        Assert.Equal(SpecialType.System_Object, SelectedParameterType(after).SpecialType);
    }

    [Fact]
    public void The_compiler_prunes_inapplicable_generic_methods_from_a_natural_method_group()
    {
        const string source = "class C { void F() {} void F<T>(int value) {} void M() { var callback = F; callback(); } }";
        var (before, after) = Compare(source);
        CheckErrors(before, "CS8917");
        CheckErrors(after, null);

        var tree = after.SyntaxTrees.Single();
        var declaration = Assert.Single(tree.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>());
        var local = Assert.IsAssignableFrom<ILocalSymbol>(after.GetSemanticModel(tree).GetDeclaredSymbol(declaration));
        Assert.Equal("System.Action", local.Type.ToDisplayString());
    }

    [Fact]
    public void The_compiler_prefers_the_better_collection_element_conversion()
    {
        const string source = """
            class C
            {
                static int M(System.ReadOnlySpan<object> x) => 0;
                static int M(System.ReadOnlySpan<string> x) => 1;
                int N() => M(["s"]);
            }
            """;
        var (before, after) = Compare(source);
        CheckErrors(before, "CS0121");
        CheckErrors(after, null);
        var parameter = Assert.IsAssignableFrom<INamedTypeSymbol>(SelectedParameterType(after));
        Assert.Equal(SpecialType.System_String, Assert.Single(parameter.TypeArguments).SpecialType);
    }

    [Theory]
    [InlineData("lock-object")]
    [InlineData("overload-resolution-priority")]
    [InlineData("method-group-natural-type-improvements")]
    [InlineData("better-conversion-from-collection-expression-element")]
    public void Reviewed_compiler_features_do_not_count_as_missing_parser_syntax(string feature)
    {
        string id = $"csharp-13.0.{feature}";
        var entry = Assert.Single(FeatureCatalog.Inventory, item => item.Id == id);
        Assert.True(entry.Reviewed);
        Assert.Equal("semantic-or-tooling", entry.Classification);
        Assert.Equal("unimplemented", entry.Status);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp13").Profile);
        Assert.DoesNotContain(id, profile.RequestedFeatures);
        Assert.DoesNotContain(id, profile.MissingFeatures);
    }

    private static (CSharpCompilation Before, CSharpCompilation After) Compare(string source)
    {
        var before = Oracle.Compile(source, LanguageVersion.CSharp12);
        var after = Oracle.Compile(source, LanguageVersion.CSharp13);
        var beforeTree = before.SyntaxTrees.Single();
        var afterTree = after.SyntaxTrees.Single();
        Assert.Empty(beforeTree.GetDiagnostics());
        Assert.Empty(afterTree.GetDiagnostics());
        Assert.True(beforeTree.GetRoot().IsEquivalentTo(afterTree.GetRoot()));

        using var prior = CSharpParser.Parse(new(source, "CSharp12", "binding.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp13", "binding.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(SyntaxDumper.Dump(prior.Tree), SyntaxDumper.Dump(current.Tree));
        return (before, after);
    }

    private static ITypeSymbol SelectedParameterType(CSharpCompilation compilation)
    {
        var tree = compilation.SyntaxTrees.Single();
        var call = Assert.Single(tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>());
        var method = Assert.IsAssignableFrom<IMethodSymbol>(compilation.GetSemanticModel(tree).GetSymbolInfo(call).Symbol);
        return Assert.Single(method.Parameters).Type;
    }

    private static void CheckErrors(CSharpCompilation compilation, string? expected)
    {
        var errors = compilation.GetDiagnostics().Where(item => item.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
        if (expected is null) Assert.Empty(errors);
        else Assert.Equal(expected, Assert.Single(errors).Id);
    }
}
