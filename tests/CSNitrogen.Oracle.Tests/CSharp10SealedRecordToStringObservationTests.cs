using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10SealedRecordToStringObservationTests
{
    [Theory]
    [InlineData("record R { public sealed override string ToString()=>\"\"; }", "ToString")]
    [InlineData("record R { public sealed override string ToString()=>\"\"; } record D : R;", "ToString")]
    [InlineData("abstract record R { public sealed override string ToString()=>\"\"; }", "ToString")]
    [InlineData("record R { public sealed override string @ToString()=>\"\"; }", "@ToString")]
    [InlineData("record R { public sealed override string ToStr\\u0069ng()=>\"\"; }", "ToStr\\u0069ng")]
    [InlineData("using Text=System.String; record R { public override sealed Text ToString()=>\"\"; }", "ToString")]
    public void Unsealed_record_overrides_compile_starting_in_csharp10(string source, string name)
    {
        var prior = Oracle.Observe(source, LanguageVersion.CSharp9);
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        var issue = Assert.Single(prior.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.Equal(name, source.Substring(issue.Location.SourceSpan.Start, issue.Location.SourceSpan.Length));
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("sealed record R { public sealed override string ToString()=>\"\"; }")]
    [InlineData("partial record R { public sealed override string ToString()=>\"\"; } sealed partial record R;")]
    [InlineData("record B { public virtual string ToString(int x)=>\"\"; } record D : B { public sealed override string ToString(int x)=>\"\"; }")]
    [InlineData("record B { public virtual string ToString<T>()=>\"\"; } record D : B { public sealed override string ToString<T>()=>\"\"; }")]
    public void Already_supported_csharp9_overrides_still_compile(string source)
    {
        var current = Oracle.Observe(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Attempting_to_override_a_sealed_inherited_method_requires_binding()
    {
        const string source = "record R { public sealed override string ToString()=>\"\"; } record D : R { public override string ToString()=>\"\"; }";
        var current = Oracle.Observe(source, LanguageVersion.CSharp10);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS0239");
    }
}
