using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11Utf8StringTests
{
    [Theory]
    [InlineData("class C { object M() => \"hello\"u8; }", "\"hello\"u8")]
    [InlineData("class C { object M() => \"é😀\"U8; }", "\"é😀\"U8")]
    [InlineData("class C { object M() => \"\"u8; }", "\"\"u8")]
    [InlineData("class C { object M() => \"\\u00e9\\0\"u8; }", "\"\\u00e9\\0\"u8")]
    [InlineData("class C { object M() => @\"a\"\"b\"u8; }", "@\"a\"\"b\"u8")]
    [InlineData("class C { object M() => @\"a\r\nb\"U8; }", "@\"a\r\nb\"U8")]
    public void Adjacent_suffix_produces_a_typed_utf8_expression(string source, string literal)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(Environment.NewLine, current.Issues));
        var tree = current.Tree;
        int node = Assert.Single(Enumerable.Range(0, tree.NodeCount),
            n => tree.Language!.GetKindName(tree.Kind(n)) == "Utf8StringExpression");
        var expression = Utf8StringExpressionExpression.Create(tree, node);
        Nitrogen.Token value = expression.Value;
        Assert.Equal(literal, tree.GetText(value.Index).ToString());
        Assert.Equal(source.IndexOf(literal, StringComparison.Ordinal), tree.Span(value.Index).Start);
    }

    [Theory]
    [InlineData("\"x\" u8")]
    [InlineData("\"x\"/*gap*/u8")]
    [InlineData("\"x\"u8More")]
    [InlineData("\"x\"u8_")]
    [InlineData("\"x\"u16")]
    [InlineData("\"x\"u 8")]
    [InlineData("'x'u8")]
    [InlineData("$\"x\"u8")]
    [InlineData("$\"{1}\"u8")]
    [InlineData("\"x\u0085y\"u8")]
    public void Malformed_or_inapplicable_suffixes_are_rejected(string expression)
    {
        using var document = Parse($"class C {{ object M() => {expression}; }}", "CSharp11");
        Assert.False(document.Accepted);
    }

    [Theory]
    [InlineData("\"x\"u8.Length")]
    [InlineData("\"x\"u8[0]")]
    [InlineData("\"x\"u8is var _")]
    [InlineData("@\"x\"U8is var _")]
    [InlineData("\"x\"u8switch { _ => 1 }")]
    [InlineData("\"a\"u8 + \"b\"U8")]
    [InlineData("flag ? \"a\"u8 : \"b\"u8")]
    [InlineData("(System.ReadOnlySpan<byte>)\"x\"u8")]
    [InlineData("$\"{\"x\"u8.Length}\"")]
    [InlineData("\"ordinary\"")]
    [InlineData("@\"ordinary\"")]
    public void Existing_expression_contexts_remain_available(string expression)
    {
        using var document = Parse($"class C {{ object M(bool flag) => {expression}; }}", "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
    }

    [Fact]
    public void Raw_UTF8_can_be_selected_separately_and_has_an_authored_suffix()
    {
        const string source = "class C { object M() => \"x\"u8; }";
        var builder = CSharp10Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        using var custom = builder.Add(Utf8StringLiteralsModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(custom.Success && !custom.HasErrors);

        const string raw = """"
            class C { object M() => """raw"""u8; }
            """";
        var withoutRawSuffix = builder.Add(RawStringLiteralsModule.Instance);
        using var unsupported = withoutRawSuffix.Build().Parse(raw, CSharp10Composition.Start);
        Assert.False(unsupported.Success && !unsupported.HasErrors);
        using var composed = withoutRawSuffix.Add(RawUtf8StringLiteralsModule.Instance).Build().Parse(raw, CSharp10Composition.Start);
        Assert.True(composed.Success && !composed.HasErrors);

        foreach (string profile in new[] { "CSharp11", "CSharp14" })
        {
            using var quoted = Parse(source, profile);
            Assert.True(quoted.Accepted, string.Join(Environment.NewLine, quoted.Issues));
            using var rawDocument = Parse(raw, profile);
            Assert.True(rawDocument.Accepted, string.Join(Environment.NewLine, rawDocument.Issues));
            var tree = rawDocument.Tree;
            int index = Assert.Single(Enumerable.Range(0, tree.NodeCount),
                node => Utf8RawStringExpressionExpression.Is(tree, node));
            var expression = Utf8RawStringExpressionExpression.Create(tree, index);
            Assert.Equal("\"\"\"raw\"\"\"", tree.GetText(expression.Value.Index).ToString());
            Assert.Equal("u8", tree.GetText(expression.Suffix.Index).ToString());
            var resolved = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve(profile).Profile);
            Assert.Contains("csharp11.utf8-regular-and-verbatim-string-literals", resolved.Features);
            Assert.Contains("csharp11.utf8-raw-string-literals", resolved.Features);
            Assert.DoesNotContain("csharp-11.0.utf-8-string-literals", resolved.MissingFeatures);
        }
    }

    [Fact]
    public void A_directive_like_line_inside_a_verbatim_literal_is_string_content()
    {
        const string source = "class C { object M() => @\"line\n#if false\nend\"u8; }";
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
        Assert.Empty(document.Directives);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "utf8.cs", []));
}
