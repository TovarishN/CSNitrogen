using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Nitrogen;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp7CompilerBoundaryTests
{
    [Fact]
    public void Task_like_return_uses_the_same_async_method_syntax()
    {
        const string source = """
            using System;
            using System.Runtime.CompilerServices;
            using System.Threading.Tasks;

            [AsyncMethodBuilder(typeof(Builder))]
            public struct CustomTask
            {
                private readonly Task task;
                public CustomTask(Task task) { this.task = task; }
                public TaskAwaiter GetAwaiter() { return task.GetAwaiter(); }
            }

            public struct Builder
            {
                private AsyncTaskMethodBuilder inner;
                public static Builder Create() { return new Builder { inner = AsyncTaskMethodBuilder.Create() }; }
                public CustomTask Task { get { return new CustomTask(inner.Task); } }
                public void SetResult() { inner.SetResult(); }
                public void SetException(Exception e) { inner.SetException(e); }
                public void SetStateMachine(IAsyncStateMachine m) { inner.SetStateMachine(m); }
                public void Start<T>(ref T machine) where T : IAsyncStateMachine { inner.Start(ref machine); }

                public void AwaitOnCompleted<TAwaiter, TMachine>(ref TAwaiter a, ref TMachine m)
                    where TAwaiter : INotifyCompletion where TMachine : IAsyncStateMachine
                {
                    inner.AwaitOnCompleted(ref a, ref m);
                }

                public void AwaitUnsafeOnCompleted<TAwaiter, TMachine>(ref TAwaiter a, ref TMachine m)
                    where TAwaiter : ICriticalNotifyCompletion where TMachine : IAsyncStateMachine
                {
                    inner.AwaitUnsafeOnCompleted(ref a, ref m);
                }
            }

            class C { static async CustomTask M() { await Task.Yield(); } }
            """;
        AssertSameSyntax(source, "CSharp6", "CSharp7", "AwaitExpression");
        var before = Oracle.Compile(source, LanguageVersion.CSharp6);
        var after = Oracle.Compile(source, LanguageVersion.CSharp7);
        AssertEquivalentSyntax(before, after);

        // Modern Roslyn supports this builder even in its C# 6 mode.
        foreach (var compilation in new[] { before, after })
        {
            using var assembly = new MemoryStream();
            var emit = compilation.Emit(assembly);
            Assert.True(emit.Success, string.Join("\n", emit.Diagnostics));
        }
    }

    [Fact]
    public void Non_task_return_is_rejected_by_the_compiler_after_parsing()
    {
        const string source = "class C { static async System.Collections.Generic.List<int> M() { return 1; } }";
        AssertSameSyntax(source, "CSharp6", "CSharp7", "AsyncModifier");
        foreach (var version in new[] { LanguageVersion.CSharp6, LanguageVersion.CSharp7 })
            Assert.Equal("CS1983", Assert.Single(Errors(Oracle.Compile(source, version))).Id);
    }

    [Theory]
    [InlineData("class C { static bool P<T>(T value) => value is string text; }")]
    [InlineData("class C { static bool P<T>(string value) => value is T item; }")]
    public void Pattern_compatibility_for_open_types_changes_after_parsing(string source)
    {
        AssertSameSyntax(source, "CSharp7", "CSharp7_1", "DeclarationPattern");
        var before = Oracle.Compile(source, LanguageVersion.CSharp7);
        var after = Oracle.Compile(source, LanguageVersion.CSharp7_1);
        AssertEquivalentSyntax(before, after);
        Assert.Equal("CS8314", Assert.Single(Errors(before)).Id);
        Assert.Empty(Errors(after));
    }

    [Fact]
    public void Incompatible_closed_types_still_fail_after_parsing()
    {
        const string source = "class C { static bool P(string value) => value is int item; }";
        AssertSameSyntax(source, "CSharp7", "CSharp7_1", "DeclarationPattern");
        foreach (var version in new[] { LanguageVersion.CSharp7, LanguageVersion.CSharp7_1 })
            Assert.Equal("CS8121", Assert.Single(Errors(Oracle.Compile(source, version))).Id);
    }

    private static void AssertSameSyntax(string source, string priorVersion, string version, string kind)
    {
        using var prior = CSharpParser.Parse(new(source, priorVersion, "boundary.cs", []));
        using var current = CSharpParser.Parse(new(source, version, "boundary.cs", []));
        Assert.True(prior.Accepted, string.Join("\n", prior.Issues));
        Assert.True(current.Accepted, string.Join("\n", current.Issues));
        var tree = current.Tree;
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), node => tree.Language!.GetKindName(tree.Kind(node)) == kind);
        Assert.Equal(SyntaxDumper.Dump(prior.Tree), SyntaxDumper.Dump(tree));
    }

    private static void AssertEquivalentSyntax(CSharpCompilation prior, CSharpCompilation current)
    {
        var before = prior.SyntaxTrees.Single().GetRoot();
        var after = current.SyntaxTrees.Single().GetRoot();
        Assert.True(before.IsEquivalentTo(after));
        Assert.Empty(before.GetDiagnostics());
        Assert.Empty(after.GetDiagnostics());
    }

    private static IEnumerable<Microsoft.CodeAnalysis.Diagnostic> Errors(CSharpCompilation compilation) =>
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error);
}
