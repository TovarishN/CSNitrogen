using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10SemanticBoundaryTests
{
    [Theory]
    [InlineData("""
        class C { const string Part = "x"; const string Whole = $"[{Part}]"; }
        """, SyntaxKind.InterpolatedStringExpression)]
    [InlineData("""
        class C { const string Whole = $"{nameof(C)}"; }
        """, SyntaxKind.InterpolatedStringExpression)]
    [InlineData("""
        struct S { public int P; } class C { S M(S s) => s with { P = 1 }; }
        """, SyntaxKind.WithExpression)]
    [InlineData("""
        class C { object M() { var x = new { P = 1 }; return x with { P = 2 }; } }
        """, SyntaxKind.WithExpression)]
    [InlineData("""
        [System.Runtime.CompilerServices.InterpolatedStringHandler]
        public struct Handler
        {
            public Handler(int literalLength, int formattedCount) {}
            public void AppendLiteral(string s) {}
            public void AppendFormatted(int i) {}
        }
        class C { void Accept(Handler h) {} void M(int i) => Accept($"value {i}"); }
        """, SyntaxKind.InterpolatedStringExpression)]
    [InlineData("""
        class C
        {
            [System.Runtime.CompilerServices.AsyncMethodBuilder(typeof(System.Runtime.CompilerServices.AsyncTaskMethodBuilder))]
            async System.Threading.Tasks.Task M() { await System.Threading.Tasks.Task.Yield(); }
        }
        """, SyntaxKind.Attribute)]
    public void The_existing_syntax_parses_in_both_profiles_and_the_compiler_enforces_the_version(
        string source, SyntaxKind kind)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp9);
        var after = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Empty(before.SyntaxDiagnostics);
        Assert.Empty(after.SyntaxDiagnostics);
        Assert.True(before.Tree.GetRoot().IsEquivalentTo(after.Tree.GetRoot()));
        Assert.Contains(after.Tree.GetRoot().DescendantNodes(), n => n.IsKind(kind));
        Assert.Contains(before.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.DoesNotContain(after.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);

        foreach (string profile in new[] { "CSharp9", "CSharp10" })
        {
            using var document = CSharpParser.Parse(new(source, profile, "candidate.cs", []));
            Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        }
    }

    [Theory]
    [InlineData("false", true)]
    [InlineData("true", false)]
    public void Definite_assignment_depends_on_the_null_coalescing_fallback(string fallback, bool assigned)
    {
        string source = $$"""
            class C
            {
                bool TryGet(out int value) { value = 42; return true; }
                int M(C other) { if (other?.TryGet(out var value) ?? {{fallback}}) return value; return 0; }
            }
            """;
        var observed = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Empty(observed.SyntaxDiagnostics);
        var errors = observed.CompilationDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error);
        if (assigned)
            Assert.Empty(errors);
        else
            Assert.Equal("CS0165", Assert.Single(errors).Id);

        using var document = CSharpParser.Parse(new(source, "CSharp10", "candidate.cs", []));
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
    }

    [Fact]
    public void A_hole_requires_a_string_constant_even_when_the_source_form_is_valid()
    {
        const string source = """
            class C { const int Number = 1; const string Value = $"{Number}"; }
            """;
        var observed = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.Empty(observed.SyntaxDiagnostics);
        Assert.Contains(observed.CompilationDiagnostics, d => d.Id == "CS0133");
        using var document = CSharpParser.Parse(new(source, "CSharp10", "candidate.cs", []));
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
    }

    [Theory]
    [InlineData(LanguageVersion.CSharp9, "CSharp9")]
    [InlineData(LanguageVersion.CSharp10, "CSharp10")]
    public void The_compiler_fills_an_omitted_caller_argument_from_the_original_source(
        LanguageVersion version, string profile)
    {
        const string source = """
            class C
            {
                static string Capture(int value,
                    [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))]
                    string expression = "fallback") => expression;
                string M(int n) => Capture(n + 1);
            }
            """;
        var compilation = Oracle.Compile(source, version);
        var tree = compilation.SyntaxTrees.Single();
        var invocation = Assert.Single(tree.GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>(),
            n => n.Expression is IdentifierNameSyntax { Identifier.ValueText: "Capture" });
        Assert.Single(invocation.ArgumentList.Arguments);
        var operation = Assert.IsAssignableFrom<IInvocationOperation>(compilation.GetSemanticModel(tree).GetOperation(invocation));
        var synthesized = Assert.Single(operation.Arguments, argument => argument.IsImplicit);
        Assert.Equal("n + 1", synthesized.Value.ConstantValue.Value);

        using var document = CSharpParser.Parse(new(source, profile, "candidate.cs", []));
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
    }

    [Theory]
    [InlineData(LanguageVersion.CSharp9)]
    [InlineData(LanguageVersion.CSharp10)]
    public void The_compiler_host_runs_incremental_generators_under_both_language_versions(LanguageVersion version)
    {
        var compilation = Oracle.Compile("partial class C {}", version);
        var driver = CSharpGeneratorDriver.Create([new Generator().AsSourceGenerator()],
            parseOptions: new CSharpParseOptions(version));
        var run = driver.RunGenerators(compilation).GetRunResult();
        Assert.Empty(run.Diagnostics);
        var generated = Assert.Single(Assert.Single(run.Results).GeneratedSources);
        Assert.Equal("member.g.cs", generated.HintName);
        Assert.Equal("partial class C { int Value => 1; }", generated.SourceText.ToString());
    }

    private sealed class Generator : IIncrementalGenerator
    {
        public void Initialize(IncrementalGeneratorInitializationContext context) =>
            context.RegisterPostInitializationOutput(output =>
                output.AddSource("member.g.cs", "partial class C { int Value => 1; }"));
    }
}
