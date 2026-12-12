using CSNitrogen.Parsing;
using CSNitrogen.Preprocessing;
using Nitrogen;

namespace CSNitrogen.Tests.Preprocessing;

public sealed class CSharp14IgnoredDirectiveTests
{
    [Theory]
    [InlineData("CSharp1")]
    [InlineData("CSharp6")]
    [InlineData("CSharp13")]
    [InlineData("CSharp14")]
    public void File_based_mode_is_independent_of_language_version(string profile)
    {
        const string prefix = "#!/usr/bin/dotnet run\r\n  #:  opaque @payload // text\r\n#:\n";
        const string source = prefix + "class C {}";
        using var document = CSharpParser.Parse(new(source, profile, "app.cs", []) { FileBasedProgram = true });
        Assert.True(document.Accepted);
        Assert.Empty(document.Issues);
        Assert.Equal(source, document.Tree.Text);
        Assert.Equal(source.Length, document.MaskedText.Length);
        Assert.Equal("class C {}", document.MaskedText[prefix.Length..]);
        Assert.Equal(source.Where(c => c is '\r' or '\n'), document.MaskedText.Where(c => c is '\r' or '\n'));
        Assert.Equal(new[] { "!", ":", ":" }, document.Directives.Select(d => d.Kind));
        Assert.Equal(new[] { "/usr/bin/dotnet run", "  opaque @payload // text", "" },
            document.Directives.Select(d => d.Argument));
        foreach (var directive in document.Directives)
        {
            Assert.Equal('#', source[directive.Span.Start]);
            Assert.Equal(directive.Argument, source[directive.ArgumentStart..directive.Span.End]);
            Assert.All(document.MaskedText[directive.Span.Start..directive.Span.End], c => Assert.Equal(' ', c));
        }
    }

    [Theory]
    [InlineData("CSharp1", "CSN1205")]
    [InlineData("CSharp13", "CSN1205")]
    [InlineData("CSharp14", "CSN1210")]
    public void Regular_mode_rejects_active_file_directives(string profile, string diagnostic)
    {
        using var document = CSharpParser.Parse(new("#:x\nclass C {}", profile, "regular.cs", []));
        Assert.False(document.Accepted);
        Assert.Equal(diagnostic, Assert.Single(document.Issues).Code);
    }

    [Theory]
    [InlineData("class Other {}\n", "CSN1211")]
    [InlineData("#if false\n#endif\n", "CSN1212")]
    public void Active_directives_have_header_placement_restrictions(string prefix, string code)
    {
        using var document = CSharpParser.Parse(new(prefix + "#:x\nclass C {}", "CSharp14", "app.cs", [])
            { FileBasedProgram = true });
        Assert.False(document.Accepted);
        Assert.Equal(code, Assert.Single(document.Issues).Code);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData(" ")]
    [InlineData("\uFEFF")]
    public void Noninitial_shebang_has_a_warning(string prefix)
    {
        var result = ConditionalPreprocessor.Process(new(prefix + "#!dotnet run\nclass C {}", new(14, 0), [])
            { FileBasedProgram = true });
        Assert.False(result.HasErrors);
        var issue = Assert.Single(result.Issues);
        Assert.Equal("CSN1213", issue.Code);
        Assert.Equal(DiagnosticSeverity.Warning, issue.Severity);
    }

    [Fact]
    public void Disabled_directives_are_preserved_without_placement_diagnostics()
    {
        const string source = "#if false\n#:x\n#!x\n#endif\nclass C {}";
        using var document = CSharpParser.Parse(new(source, "CSharp14", "app.cs", []) { FileBasedProgram = true });
        Assert.True(document.Accepted);
        Assert.Empty(document.Issues);
        var disabled = document.Directives.Where(d => d.Kind is ":" or "!").ToArray();
        Assert.Equal(2, disabled.Length);
        Assert.All(disabled, d => Assert.False(d.Active));
    }

    [Fact]
    public void Directive_like_text_in_comments_and_multiline_literals_is_kept()
    {
        const string source = "/*\n#:comment\n*/\nclass C { string S = \"\"\"\n#!literal\n#:literal\n\"\"\"; }";
        using var document = CSharpParser.Parse(new(source, "CSharp14", "app.cs", []) { FileBasedProgram = true });
        Assert.True(document.Accepted);
        Assert.Empty(document.Directives);
        Assert.Equal(source, document.MaskedText);
    }

    [Theory]
    [InlineData("# !x", "CSN1204")]
    [InlineData("# :x", "CSN1204")]
    [InlineData("class C {} #:x", "CSN1001")]
    public void Sigils_must_be_contiguous_and_begin_the_directive_line(string source, string diagnostic)
    {
        var result = ConditionalPreprocessor.Process(new(source, new(14, 0), []) { FileBasedProgram = true });
        Assert.True(result.HasErrors);
        Assert.Contains(result.Issues, i => i.Code == diagnostic);
        if (source.StartsWith("class", StringComparison.Ordinal))
            Assert.StartsWith("class C {}", result.MaskedText);
    }

    [Fact]
    public void Incremental_prefix_edit_rechecks_header_placement()
    {
        var original = new ParseRequest("// comment\n#:x\nclass C {}", "CSharp14", "app.cs", [])
            { FileBasedProgram = true };
        var edited = original with { Source = "class Other {}\n#:x\nclass C {}" };
        using var before = CSharpParser.ParseIncremental(original);
        using var incremental = CSharpParser.Reparse(before, edited, [TextChange.Between(original.Source, edited.Source)]);
        using var full = CSharpParser.Parse(edited);
        Assert.True(before.Accepted);
        Assert.False(incremental.Accepted);
        Assert.Equal(full.MaskedText, incremental.MaskedText);
        Assert.Equal(full.Directives, incremental.Directives);
        Assert.Equal(full.Issues, incremental.Issues);
        Assert.Equal("CSN1211", Assert.Single(incremental.Issues).Code);
    }

    [Fact]
    public void Incremental_edit_can_change_the_file_based_option()
    {
        var original = new ParseRequest("#:x\nclass C {}", "CSharp14", "app.cs", []) { FileBasedProgram = true };
        var edited = original with { Source = "#:x\nclass D {}", FileBasedProgram = false };
        using var before = CSharpParser.ParseIncremental(original);
        using var incremental = CSharpParser.Reparse(before, edited, [TextChange.Between(original.Source, edited.Source)]);
        using var full = CSharpParser.Parse(edited);
        Assert.True(before.Accepted);
        Assert.False(incremental.Accepted);
        Assert.Equal(full.Issues, incremental.Issues);
        Assert.Equal("CSN1210", Assert.Single(incremental.Issues).Code);
    }
}
