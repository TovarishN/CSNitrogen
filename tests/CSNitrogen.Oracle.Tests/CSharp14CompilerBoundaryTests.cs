using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Nitrogen;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14CompilerBoundaryTests
{
    [Theory]
    [InlineData("class C { static T Head<T>(System.ReadOnlySpan<T> s)=>s[0]; int M(int[] a)=>Head(a); }", "CS0411", "C.Head<int>(System.ReadOnlySpan<int>)")]
    [InlineData("static class E { public static int Measure(this System.ReadOnlySpan<int> s)=>s.Length; } class C { int M(int[] a)=>a.Measure(); }", "CS1929", "System.ReadOnlySpan<int>.Measure()")]
    [InlineData("class C { static int Pick(object x)=>1; static int Pick(System.ReadOnlySpan<int> x)=>2; int M(int[] a)=>Pick(a); }", "CS0121", "C.Pick(System.ReadOnlySpan<int>)")]
    public void Span_conversions_change_inference_and_overload_resolution(string source, string priorError, string selected)
    {
        AssertSameSyntax(source);
        var before = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Equal(priorError, Assert.Single(Errors(before)).Id);
        var after = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.Empty(Errors(after));
        var (model, expression) = LastExpression(after);
        var symbol = Assert.IsAssignableFrom<IMethodSymbol>(model.GetSymbolInfo(expression).Symbol);
        Assert.Equal(selected, symbol.ToDisplayString());
    }

    [Fact]
    public void Covariant_span_conversion_is_reported_as_a_span_conversion()
    {
        const string source = "class C { System.ReadOnlySpan<object> M(System.Span<string> s)=>s; }";
        AssertSameSyntax(source);
        var before = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Equal("CS0029", Assert.Single(Errors(before)).Id);
        var after = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.Empty(Errors(after));
        var (model, expression) = LastExpression(after);
        var conversion = model.GetConversion(expression);
        Assert.True(conversion.IsSpan);
        Assert.True(conversion.IsImplicit);
    }

    [Fact]
    public void String_to_span_uses_the_new_conversion_category()
    {
        const string source = "class C { System.ReadOnlySpan<char> M(string s)=>s; }";
        AssertSameSyntax(source);
        var before = Oracle.Compile(source, LanguageVersion.CSharp13);
        var after = Oracle.Compile(source, LanguageVersion.CSharp14);
        Assert.Empty(Errors(before));
        Assert.Empty(Errors(after));
        var (beforeModel, beforeExpression) = LastExpression(before);
        var (afterModel, afterExpression) = LastExpression(after);
        Assert.True(beforeModel.GetConversion(beforeExpression).IsUserDefined);
        Assert.True(afterModel.GetConversion(afterExpression).IsSpan);
    }

    [Fact]
    public void Span_spelling_alone_does_not_change_type_inference()
    {
        const string source = """
            namespace Demo { public ref struct ReadOnlySpan<T> {} }
            class C { static T Head<T>(Demo.ReadOnlySpan<T> s)=>default; int M(int[] a)=>Head(a); }
            """;
        AssertSameSyntax(source);
        foreach (var version in new[] { LanguageVersion.CSharp13, LanguageVersion.CSharp14 })
            Assert.Equal("CS0411", Assert.Single(Errors(Oracle.Compile(source, version))).Id);
    }

    [Fact]
    public void Method_group_conversion_retains_the_enumerable_receiver()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            static class E
            {
                public static void M(this Span<int> s,int x){}
                public static void M(this IEnumerable<int> e,int x){}
            }
            class C { Action<int> N(int[] a)=>a.M; }
            """;
        AssertSameSyntax(source);
        foreach (var version in new[] { LanguageVersion.CSharp13, LanguageVersion.CSharp14 })
        {
            var compilation = Oracle.Compile(source, version);
            Assert.Empty(Errors(compilation));
            var (model, expression) = LastExpression(compilation);
            var method = Assert.IsAssignableFrom<IMethodSymbol>(model.GetSymbolInfo(expression).Symbol);
            Assert.Equal("System.Collections.Generic.IEnumerable<int>.M(int)", method.ToDisplayString());
        }
    }

    [Theory]
    [InlineData("F()", "CS0854", null)]
    [InlineData("F(x:1,y:2)", "CS0853", null)]
    [InlineData("F(y:2,x:1)", "CS0853", "CS9307")]
    public void Optional_and_named_arguments_in_expression_trees_are_checked_by_the_compiler(
        string call, string priorError, string? currentError)
    {
        const string prefix = "using System; using System.Linq.Expressions; class C { static int F(int x=4,int y=2)=>x+y; ";
        string source = prefix + "Expression<Func<int>> M()=>()=>" + call + "; }";
        AssertSameSyntax(source);
        var before = Oracle.Compile(source, LanguageVersion.CSharp13);
        Assert.Equal(priorError, Assert.Single(Errors(before)).Id);
        var after = Oracle.Compile(source, LanguageVersion.CSharp14);
        if (currentError is null)
        {
            using var image = new MemoryStream();
            var emitted = after.Emit(image);
            Assert.True(emitted.Success, string.Join(" | ", emitted.Diagnostics));
        }
        else
            Assert.Equal(currentError, Assert.Single(Errors(after)).Id);

        string delegateSource = prefix + "Func<int> M()=>()=>" + call + "; }";
        AssertSameSyntax(delegateSource);
        Assert.Empty(Errors(Oracle.Compile(delegateSource, LanguageVersion.CSharp13)));
        Assert.Empty(Errors(Oracle.Compile(delegateSource, LanguageVersion.CSharp14)));
    }

    [Theory]
    [InlineData("csharp-14.0.first-class-span-types")]
    [InlineData("csharp-14.0.optional-and-named-arguments-in-expression-trees")]
    public void Reviewed_compiler_features_do_not_count_as_missing_parser_syntax(string id)
    {
        var entry = Assert.Single(FeatureCatalog.Inventory, item => item.Id == id);
        Assert.True(entry.Reviewed);
        Assert.Equal("semantic-or-tooling", entry.Classification);
        Assert.Equal("unimplemented", entry.Status);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        Assert.DoesNotContain(id, profile.RequestedFeatures);
        Assert.DoesNotContain(id, profile.MissingFeatures);
    }

    private static void AssertSameSyntax(string source)
    {
        using var prior = CSharpParser.Parse(new(source, "CSharp13", "compiler-boundaries.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp14", "compiler-boundaries.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(SyntaxDumper.Dump(prior.Tree), SyntaxDumper.Dump(current.Tree));
    }

    private static Microsoft.CodeAnalysis.Diagnostic[] Errors(CSharpCompilation compilation) => compilation.GetDiagnostics()
        .Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error).ToArray();

    private static (Microsoft.CodeAnalysis.SemanticModel Model, ExpressionSyntax Expression) LastExpression(CSharpCompilation compilation)
    {
        var tree = compilation.SyntaxTrees.Single();
        return (compilation.GetSemanticModel(tree),
            tree.GetRoot().DescendantNodes().OfType<ArrowExpressionClauseSyntax>().Last().Expression);
    }
}
