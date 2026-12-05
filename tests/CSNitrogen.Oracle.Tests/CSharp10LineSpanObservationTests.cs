using CSNitrogen.Preprocessing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10LineSpanObservationTests
{
    [Theory]
    [InlineData("(10,4)-(12,8) 2 \"template.cs\"")]
    [InlineData("(10,4)-(12,8) \"template.cs\"")]
    [InlineData("( 0010 , 4 ) - ( 12 , 8 ) 0002 \"a//b.cs\" // trailing comment")]
    [InlineData("(10,4)-(10,4) \"\"")]
    [InlineData("(16707565,65536)-(16707565,65536) 65536 \"C:\\path\\file.cs\"")]
    public void Valid_spans_match_Roslyn_on_first_and_later_lines_and_at_directive_boundaries(string argument)
    {
        string source = "#line " + argument + "\r\n/*🧪*/ class A {}\r\nclass B {}\r\n#line 40\r\nclass C {}";
        var tree = Parse(source);
        var result = ConditionalPreprocessor.Process(new(source, new(10, 0), []));
        Assert.DoesNotContain(tree.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.False(result.HasErrors);
        int start = source.IndexOf("/*", StringComparison.Ordinal);
        int later = source.IndexOf("class B", StringComparison.Ordinal);
        int reset = source.IndexOf("class C", StringComparison.Ordinal);
        foreach (var (position, length) in new[] {
            (start, 0), (start, 5), (start + 1, 7), (start + 2, 4), (start + 3, 0),
            (start + 4, later - start), (later, 4), (later, reset - later + 1), (reset, 5)
        })
        {
            var expected = tree.GetMappedLineSpan(new TextSpan(position, length));
            var actual = result.MapSpanExact(new(position, length));
            Assert.Equal(expected.HasMappedPath ? expected.Path : null, actual.File);
            Assert.Equal(expected.StartLinePosition.Line, (int)actual.Start.Line);
            Assert.Equal(expected.StartLinePosition.Character, actual.Start.Character);
            Assert.Equal(expected.EndLinePosition.Line, (int)actual.End.Line);
            Assert.Equal(expected.EndLinePosition.Character, actual.End.Character);
        }
    }

    [Theory]
    [InlineData("line(10,4)-(12,8) \"m\"", "CS9028")]
    [InlineData(" line(10,4)-(12,8) \"m\"", "CS9028")]
    [InlineData("line (10,4)-(12,8)\"m\"", "CS9028")]
    [InlineData("line (10,4)-(12,8)2 \"m\"", "CS9028")]
    [InlineData("line (10,4)-(12,8) 2\"m\"", "CS9028")]
    [InlineData("line (10,4)-(10,3) \"m\"", "CS8939")]
    [InlineData("line (11,4)-(10,5) \"m\"", "CS8939")]
    [InlineData("line (10,0)-(12,8) \"m\"", "CS8938")]
    [InlineData("line (16707566,4)-(16707566,8) \"m\"", "CS8938")]
    [InlineData("line (10,65537)-(12,8) \"m\"", "CS8938")]
    [InlineData("line (10,4)-(12,8) 0 \"m\"", "CS8938")]
    [InlineData("line (10,4)-(12,8) 65537 \"m\"", "CS8938")]
    [InlineData("line (10,4)-(12,8)", "CS1578")]
    [InlineData("line (10,4)-(12,8) \"", "CS1010")]
    [InlineData("line (10,4)-(12,8) \"m\" /* trailing block comment */", "CS1025")]
    public void Malformed_span_reports_an_error_and_restores_physical_coordinates(string directive, string diagnostic)
    {
        string source = "#line 30 \"previous.cs\"\n#" + directive + "\nclass C {}";
        var tree = Parse(source);
        var result = ConditionalPreprocessor.Process(new(source, new(10, 0), []));
        Assert.Contains(tree.GetDiagnostics(), d => d.Id == diagnostic);
        Assert.Contains(result.Issues, i => i.Code == "CSN1207");
        int start = source.IndexOf("class", StringComparison.Ordinal);
        var expected = tree.GetMappedLineSpan(new TextSpan(start, 5));
        var actual = result.MapSpanExact(new(start, 5));
        Assert.False(expected.HasMappedPath);
        Assert.Null(actual.File);
        Assert.Equal(expected.StartLinePosition.Line, (int)actual.Start.Line);
    }

    [Theory]
    [InlineData("#line\u001A(10,4)-(12,8) \"m.cs\"")]
    [InlineData("#line (10,\uFEFF4)-(12,8)\u001A2\uFEFF\"m.cs\"\u001A// comment")]
    [InlineData("\u001A#\u001Aline (10,4)-(12,8) \"m.cs\"")]
    public void Roslyn_directive_whitespace_is_accepted(string directive)
    {
        string source = directive + "\nclass C {}";
        var tree = Parse(source);
        var result = ConditionalPreprocessor.Process(new(source, new(10, 0), []));
        Assert.DoesNotContain(tree.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.False(result.HasErrors);
        Assert.Equal("m.cs", result.MapLocationExact(source.IndexOf("class", StringComparison.Ordinal)).File);
    }

    [Theory]
    [InlineData("#line 40\u001A\"next.cs\"", "next.cs", 39, false)]
    [InlineData("#line hidden\u001A", null, 2, true)]
    public void Ordinary_directives_after_an_enhanced_directive_accept_Roslyn_whitespace(
        string directive, string? file, int line, bool hidden)
    {
        string source = "#line (10,4)-(12,8) \"template.cs\"\n" + directive + "\nclass C {}";
        var tree = Parse(source);
        var result = ConditionalPreprocessor.Process(new(source, new(10, 0), []));
        Assert.DoesNotContain(tree.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.False(result.HasErrors);
        var mapped = result.MapLocationExact(source.IndexOf("class C", StringComparison.Ordinal));
        Assert.Equal(file, mapped.File);
        Assert.Equal(line, (int)mapped.LogicalLine);
        Assert.Equal(hidden, mapped.Hidden);
    }

    [Theory]
    [InlineData("#line 40 garbage", false)]
    [InlineData("#line 40 \"next.cs\" garbage", false)]
    [InlineData("#line 40\"next.cs\"", false)]
    [InlineData("#line 40 \"next.cs", false)]
    [InlineData("#line hidden extra", true)]
    [InlineData("#line default extra", false)]
    [InlineData("#line 0", false)]
    [InlineData("/* misplaced */ #line (30,4)-(32,8) \"other.cs\"", false)]
    [InlineData("class First {} #line 40", false)]
    public void Recovery_from_a_directive_following_the_enhanced_directive_matches_Roslyn(
        string directive, bool hidden)
    {
        string source = "#line (10,4)-(12,8) 2 \"template.cs\"\n" + directive + "\nclass C {}";
        var tree = Parse(source);
        var result = ConditionalPreprocessor.Process(new(source, new(10, 0), []));
        Assert.Contains(tree.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.True(result.HasErrors);
        int start = source.IndexOf("class C", StringComparison.Ordinal);
        var expected = tree.GetMappedLineSpan(new TextSpan(start, 5));
        var actual = result.MapSpanExact(new(start, 5));
        Assert.Equal(expected.HasMappedPath ? expected.Path : null, actual.File);
        Assert.Equal(expected.StartLinePosition.Line, (int)actual.Start.Line);
        Assert.Equal(hidden, actual.Hidden);
    }

    private static SyntaxTree Parse(string source) =>
        CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp10), "generated.cs");
}
