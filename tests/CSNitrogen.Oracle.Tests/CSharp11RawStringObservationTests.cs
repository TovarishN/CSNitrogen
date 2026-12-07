using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using SyntaxDumper = Nitrogen.SyntaxDumper;
using TextChange = Nitrogen.TextChange;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public sealed class CSharp11RawStringObservationTests
{
    private static readonly CSharpParseOptions Options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp11);

    private static string Q(int n) => new('"', n);
    private static string I(int d, int q, string body) => new string('$', d) + Q(q) + body + Q(q);
    private static string P(int q, string body) => I(0, q, body);

    private static readonly (string Name, string Expr, bool Valid)[] Cases =
    [
        ("short content quote run", P(4, "a" + Q(3) + "b"), true),
        ("adjacent quote only run", Q(6), false),
        ("short close", Q(4) + "a" + Q(3), false),
        ("overlong close", Q(3) + "a" + Q(4), false),
        ("multiline CRLF", P(3, "\r\n    a\r\n    "), true),
        ("midline closing delimiter", P(3, "\n    a "), false),
        ("under-indented line", P(3, "\n a\n    "), false),
        ("whitespace content", P(3, "  "), true),
        ("plain UTF-8 suffix", P(3, "café") + "u8", true),
        ("suffix separated by trivia", P(3, "café") + " u8", false),
        ("interpolated UTF-8 suffix", I(1, 3, "{1}") + "u8", false),
        ("excess brace spans", I(2, 4, "left{{{1+2}}}right"), true),
        ("bare closing brace run", I(2, 3, "a}}"), false),
        ("opening brace run at double width", I(2, 3, "{{{{1}}"), false),
        ("nested owners", I(2, 9, "{{" + I(1, 3, "{1+2}") + "}}{{3+4}}"), true),
        ("object initializer next to width-two close", I(2, 3, "{{new C { P = 1}}}"), true),
        ("alignment, format and excess brace", I(2, 3, "{{1+2,8:000}}}"), true),
        ("open braces in raw format", I(2, 3, "{{1:a{b}}"), false),
        ("double quote run in raw format", I(2, 4, "{{1:a" + Q(2) + "b}}"), false),
        ("single quote character in raw format", I(2, 4, "{{1:a" + Q(1) + "b}}"), false),
        ("short closing brace in raw format", I(2, 3, "{{1:a}b}}"), false),
        ("empty raw format", I(2, 3, "{{1:}}"), true),
        ("raw format newline", I(2, 3, "{{1:a\nb}}"), true),
        ("raw format trailing space", I(2, 3, "{{1:000 }}"), true),
        ("space before interpolation close", I(2, 3, "{{1 /* gap */ }}"), true),
        ("newline within hole", I(2, 3, "{{1+\n2}}"), true),
        ("directive spelling within body", P(3, "\n#if literal\n"), true),
        ("empty multiline raw string", P(3, "\n\n"), true),
        ("one line break only", P(3, "\n"), false),
        ("overlong close after format", I(2, 3, "{{1:000}}}}"), false),
        ("quote after an opening brace excess", I(2, 4, "{{{" + P(3, "x") + "}}}"), true),
        ("closing delimiter prefix of UTF-8 suffix", P(3, "a") + "U8", true),
        ("blank line with shorter indent", P(3, "\n    a\n  \n    "), true),
        ("blank line with mismatched indent", P(3, "\n    a\n\t\n    "), false),
        ("unparenthesized conditional", I(1, 3, "{flag ? 1 : 2}"), false),
        ("parenthesized conditional", I(1, 3, "{(flag ? 1 : 2)}"), true),
        ("nested raw text does not close an expression bracket", I(2, 3, "{{(" + P(3, ")") + " == \")\" ? 1 : 2)}}"), true),
        ("raw text cannot group an unparenthesized conditional", I(2, 3, "{{" + P(3, "(") + " == \"(\" ? 1 : 2}}"), false),
        ("nested raw UTF8 text does not start a format", I(2, 3, "{{" + P(3, "::") + "u8}}"), true),
        ("double colon format", I(1, 3, "{x::000}"), true),
        ("nested raw under regular", "$\"before { " + I(2, 3, "{{1}}") + " } after\"", true),
        ("raw under regular with directive-like text", "$\"before { " + P(3, "\n#if literal\n") + " } after\"", true),
        ("hole newline ignores inner indentation", I(2, 3, "\n    {{\n1+2\n}}\n    "), true),
        ("interpolation before indentation", I(2, 3, "\n{{1}}\n    "), false),
        ("format directive-like text", I(2, 3, "{{1:a\n#if literal\nb}}"), true),
        ("directive spelling in the expression", I(2, 3, "{{1+\n#if ON\n2\n#endif\n}}"), false),
        ("raw UTF8 adjacent is", P(3, "raw") + "u8is var _", true),
        ("raw UTF8 separated by comment", P(3, "raw") + "/*gap*/u8", false),
        ("raw UTF8 adjacent identifier", P(3, "raw") + "u8More", false),
        ("raw opening U+0085", P(3, "\u0085  a\u0085  "), true),
        ("plain whitespace VT in indent", P(3, "\n\va\n\v"), true),
    ];

    public static IEnumerable<object[]> ExpressionCases() =>
        Cases.Select(item => new object[] { item.Name, item.Expr, item.Valid });

    [Theory]
    [MemberData(nameof(ExpressionCases))]
    public void Raw_string_syntax_agrees_with_pinned_roslyn(string name, string expression, bool valid)
    {
        string source = "class C { object P => " + expression + "; }";
        var syntax = CSharpSyntaxTree.ParseText(source, Options);
        Assert.Equal(valid, !syntax.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error));

        using var parsed = CSharpParser.Parse(new(source, "CSharp11", "raw-fixture.cs", []));
        Assert.True(parsed.Accepted == valid, $"{name}: {string.Join(" | ", parsed.Issues.Select(d => d.Message))}");
    }

    [Theory]
    [InlineData("CSharp10", false)]
    [InlineData("CSharp11", true)]
    [InlineData("CSharp12", true)]
    [InlineData("CSharp13", true)]
    [InlineData("CSharp14", true)]
    public void Raw_strings_follow_the_selected_version(string profile, bool valid)
    {
        string source = "class C { string P => " + I(2, 4, "{{1+2}}") + "; }";
        using var parsed = CSharpParser.Parse(new(source, profile, "raw-profile.cs", []));
        Assert.True(parsed.Accepted == valid, string.Join(" | ", parsed.Issues.Select(d => d.Message)));
    }

    public static IEnumerable<object[]> DirectiveCases()
    {
        yield return ["class C { string P => " + P(3, "\n#if literal\n") + ";\n#if ON\nint X;\n#endif\n}"];
        yield return ["class C {\n#if OFF\n" + Q(5) + " unterminated\n#endif\nint X;\n}"];
    }

    [Theory]
    [MemberData(nameof(DirectiveCases))]
    public void Directive_scanning_agrees_with_roslyn(string source)
    {
        var syntax = CSharpSyntaxTree.ParseText(source, Options.WithPreprocessorSymbols("ON"));
        Assert.DoesNotContain(syntax.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(syntax.GetRoot().DescendantNodes().OfType<VariableDeclaratorSyntax>(), node => node.Identifier.Text == "X");

        using var parsed = CSharpParser.Parse(new(source, "CSharp11", "raw-directives.cs", ["ON"]));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues.Select(d => d.Message)));
        Assert.Contains(Enumerable.Range(0, parsed.Tree.NodeCount), node => parsed.Tree.GetText(node).SequenceEqual("X"));
    }

    [Fact]
    public void The_depth_zero_format_boundary_preserves_the_alias_shaped_format()
    {
        string expression = I(1, 3, "{global::System.String.Empty}");
        string source = "class C { string P => " + expression + "; }";
        var syntax = CSharpSyntaxTree.ParseText(source, Options);
        Assert.DoesNotContain(syntax.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        var hole = Assert.Single(syntax.GetRoot().DescendantNodes().OfType<InterpolationSyntax>());
        Assert.Equal("global", hole.Expression.ToString());
        Assert.Equal(":System.String.Empty", hole.FormatClause?.FormatStringToken.Text);
        using var candidate = CSharpParser.Parse(new(source, "CSharp11", "raw-format-boundary.cs", []));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues));
        AssertRoslynHoles(source, candidate);

        string grouped = "class C { string P => " + I(1, 3, "{(global::System.String.Empty)}") + "; }";
        var groupedSyntax = CSharpSyntaxTree.ParseText(grouped, Options);
        Assert.DoesNotContain(groupedSyntax.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);
        Assert.Null(Assert.Single(groupedSyntax.GetRoot().DescendantNodes().OfType<InterpolationSyntax>()).FormatClause);
        using var parsed = CSharpParser.Parse(new(grouped, "CSharp11", "raw-format-boundary.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues.Select(issue => issue.Message)));
        AssertRoslynHoles(grouped, parsed);
    }

    [Fact]
    public void A_short_raw_hole_close_keeps_following_directives_visible_during_recovery()
    {
        const string source = "class C { string P => $$\"\"\"{{1};\n#if ON\nint X;\n#endif\n}";
        var syntax = CSharpSyntaxTree.ParseText(source, Options.WithPreprocessorSymbols("ON"));
        Assert.Contains(syntax.GetDiagnostics(), item => item.Id == "CS9005");
        Assert.Equal(2, syntax.GetRoot().DescendantTrivia(descendIntoTrivia: true).Count(trivia => trivia.IsDirective));

        using var candidate = CSharpParser.Parse(new(source, "CSharp11", "raw-short-close.cs", ["ON"]));
        Assert.False(candidate.Accepted);
        Assert.Equal(new[] { "if", "endif" }, candidate.Directives.Select(directive => directive.Kind));
    }

    [Fact]
    public void Deeply_nested_regular_interpolations_preserve_the_enclosing_raw_fence()
    {
        string nested = "1";
        for (int i = 0; i < 132; i++)
            nested = "$\"{" + nested + "}\"";
        string source = "class C { string P => " + I(2, 4, "{{" + nested + ":outer}}") + "; }"
            + "\n#if ON\nclass D {}\n#endif";
        var syntax = CSharpSyntaxTree.ParseText(source, Options.WithPreprocessorSymbols("ON"));
        Assert.DoesNotContain(syntax.GetDiagnostics(), item => item.Severity == DiagnosticSeverity.Error);

        using var candidate = CSharpParser.Parse(new(source, "CSharp11", "deep-raw-hole.cs", ["ON"]));
        Assert.Equal(new[] { "if", "endif" }, candidate.Directives.Select(directive => directive.Kind));
        Assert.True(candidate.Accepted, string.Join(" | ", candidate.Issues.Select(issue => issue.Message)));
        AssertRoslynHoles(source, candidate);
    }

    public static IEnumerable<object[]> BoundedCases()
    {
        yield return [I(1, 3, "{Alias::C.X}"), true];
        yield return [I(1, 3, "{global::System.String.Concat(" + P(3, "a") + ")}"), false];
        yield return [I(1, 3, "{(global::System.String.Concat(" + P(3, "a") + "))}"), true];
        yield return [I(2, 4, "{{1, global::System.Int32.MaxValue}}"), true];
        yield return [I(2, 4, "{{F(\":\", ':', @\":\") /* : } */, 8:000}}"), true];
        yield return [I(2, 4, "{{1 + // : }\n2:000}}"), true];
        yield return [I(2, 4, "{{F($\":{x:000}\"):outer}}"), true];
        yield return [I(2, 5, "{{" + I(1, 3, "{global::System.String.Empty}") + ":outer}}"), true];
        yield return [I(2, 4, "{{F(a[1..2], new C { P = 1 }):outer}}"), true];
        yield return [I(1, 3, "{flag ? 1 : 2}"), false];
        yield return [I(1, 3, "{(flag ? 1 : 2), 8:000}"), true];
        yield return [I(1, 3, "{1+:000}"), false];
        yield return [I(1, 3, "{1,+:000}"), false];
        yield return [I(1, 3, "{1/*trailing*/:}"), true];
        yield return [I(1, 3, "{1 :000}"), true];
        yield return [I(1, 3, "{1:\nformat}"), true];
    }

    [Theory]
    [MemberData(nameof(BoundedCases))]
    public void Bounded_syntax_matches_roslyn_expression_alignment_format_and_source_spans(string expression, bool valid)
    {
        string source = "class C { string P => " + expression + "; }";
        var syntax = CSharpSyntaxTree.ParseText(source, Options);
        Assert.Equal(valid, !syntax.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error));
        using var candidate = CSharpParser.Parse(new(source, "CSharp11", "fence-expression.cs", []));
        Assert.True(candidate.Accepted == valid, string.Join(" | ", candidate.Issues));
        if (valid)
            AssertRoslynHoles(source, candidate);
    }

    [Fact]
    public void Moving_the_fence_keeps_incremental_trees_and_diagnostics_equal_to_a_fresh_parse()
    {
        string Alias(string contents) => "class C { string P => " + I(1, 3, contents) + "; } class D { int Q => 1; }";
        string before = Alias("{global::System.String.Empty}");
        string after = Alias("{(global::System.String.Empty)}");
        string invalid = Alias("{global::System.String.Concat(" + P(3, "a") + ")}");
        ParseRequest Request(string source) => new(source, "CSharp11", "fence-edit.cs", []);
        using var start = CSharpParser.ParseIncremental(Request(before));
        using var updated = CSharpParser.Reparse(start, Request(after), [TextChange.Between(before, after)]);
        using var bad = CSharpParser.Reparse(updated, Request(invalid), [TextChange.Between(after, invalid)]);
        using var restored = CSharpParser.Reparse(bad, Request(before), [TextChange.Between(invalid, before)]);
        Assert.True(start.Accepted);
        Assert.True(updated.Accepted, string.Join(" | ", updated.Issues));
        Assert.False(bad.Accepted);
        Assert.True(restored.Accepted);

        foreach (var edited in new[] { updated, bad, restored })
        {
            using var fresh = CSharpParser.ParseIncremental(Request(edited.OriginalText));
            Assert.Equal(fresh.Issues, edited.Issues);
            Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(edited.Tree));
            if (edited.Accepted)
                AssertRoslynHoles(edited.OriginalText, edited);
        }
        Assert.True(updated.ReusedNodes > 0);
    }

    static void AssertRoslynHoles(string source, ParseDocument candidate)
    {
        var root = CSharpSyntaxTree.ParseText(source, Options).GetRoot();
        var expected = root.DescendantNodes().OfType<InterpolationSyntax>()
            .Where(item => item.Ancestors().OfType<InterpolatedStringExpressionSyntax>().First()
                .StringStartToken.Text.Contains("\"\"\"", StringComparison.Ordinal))
            .OrderBy(item => item.SpanStart)
            .Select(item => (item.SpanStart, item.Span.Length, item.Expression.ToString(),
                item.AlignmentClause?.Value.ToString(), item.FormatClause?.FormatStringToken.Text))
            .ToArray();

        var tree = candidate.Tree;
        var actual = Enumerable.Range(0, tree.NodeCount)
            .Where(node => RawInterpolatedStringExpression_HoleNode.Is(tree, node))
            .Select(node =>
            {
                var hole = RawInterpolatedStringExpression_HoleNode.Create(tree, node);
                var span = tree.Span(node);
                string? format = null;
                if (RawInterpolatedStringExpression_FormatTailNode.Is(tree, hole.Tail.Index))
                {
                    var tail = RawInterpolatedStringExpression_FormatTailNode.Create(tree, hole.Tail.Index);
                    format = tail.Format.HasValue ? tree.GetText(tail.Format.Value.Index).ToString() : "";
                }
                string? alignment = hole.Alignment.HasValue ? tree.GetText(hole.Alignment.Value.Value.Index).ToString() : null;
                return (span.Start, span.Length, tree.GetText(hole.Expression.Index).ToString(), alignment, format);
            }).OrderBy(item => item.Start).ToArray();
        Assert.Equal(expected, actual);
    }
}
