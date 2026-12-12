using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp14IgnoredDirectiveObservationTests
{
    [Theory]
    [InlineData("CSharp1", LanguageVersion.CSharp1)]
    [InlineData("CSharp13", LanguageVersion.CSharp13)]
    [InlineData("CSharp14", LanguageVersion.CSharp14)]
    public void Active_directive_offsets_match_Roslyn_in_file_based_mode(string profile, LanguageVersion version)
    {
        const string source = "#!/usr/bin/dotnet run\r\n  #:package example@1\n#:opaque ! @\nclass C {}";
        var compiler = CSharpSyntaxTree.ParseText(source,
            new CSharpParseOptions(version).WithFeatures([new("FileBasedProgram", "true")]));
        Assert.Empty(compiler.GetDiagnostics());
        using var parsed = CSharpParser.Parse(new(source, profile, "app.cs", []) { FileBasedProgram = true });
        Assert.True(parsed.Accepted);
        var directives = compiler.GetRoot().DescendantTrivia().Select(t => t.GetStructure()).OfType<DirectiveTriviaSyntax>();
        Assert.Equal(directives.Select(d => (d.Span.Start, d.Kind())),
            parsed.Directives.Select(d => (d.Span.Start, d.Kind == "!" ? SyntaxKind.ShebangDirectiveTrivia : SyntaxKind.IgnoredDirectiveTrivia)));
    }

    [Theory]
    [InlineData("#:x\nclass C {}", false, "CS9298", "CSN1210")]
    [InlineData("#!dotnet run\nclass C {}", false, "CS9314", "CSN1210")]
    [InlineData("class C {}\n#:x", true, "CS9297", "CSN1211")]
    [InlineData("#if false\n#endif\n#:x\nclass C {}", true, "CS9299", "CSN1212")]
    public void Active_placement_and_mode_rejections_match_Roslyn(
        string source, bool fileBasedProgram, string compilerCode, string parserCode)
    {
        var options = new CSharpParseOptions(LanguageVersion.CSharp14);
        if (fileBasedProgram)
            options = options.WithFeatures([new("FileBasedProgram", "true")]);
        var compiler = CSharpSyntaxTree.ParseText(source, options);
        var diagnostic = Assert.Single(compiler.GetDiagnostics());
        Assert.Equal(compilerCode, diagnostic.Id);
        Assert.Equal(Microsoft.CodeAnalysis.DiagnosticSeverity.Error, diagnostic.Severity);

        using var parsed = CSharpParser.Parse(new(source, "CSharp14", "app.cs", []) { FileBasedProgram = fileBasedProgram });
        Assert.False(parsed.Accepted);
        var issue = Assert.Single(parsed.Issues);
        Assert.Equal(parserCode, issue.Code);
        Assert.Equal(issue.Span.Start + 1, diagnostic.Location.SourceSpan.Start);
    }
}
