using CSNitrogen.Parsing;
using CSNitrogen.Preprocessing;
using Nitrogen;

namespace CSNitrogen.Tests.Preprocessing;

public class CSharp10LineSpanTests
{
    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(14, true)]
    public void Span_directive_requires_csharp10(int version, bool accepted)
    {
        const string source = "#line (20,5)-(22,12) 2 \"template.cs\"\nclass C {}";
        using var document = CSharpParser.Parse(new(source, $"CSharp{version}", "generated.cs", []));
        Assert.Equal(accepted, document.Accepted);
        Assert.Equal(!accepted, document.Issues.Any(i =>
            i.Code == "CSN1205" && i.Category == IssueCategory.UnavailableFeature));
        if (accepted)
        {
            Assert.Equal("template.cs", Assert.Single(document.ExactLineMappings).File);
            Assert.Equal(source.Length, document.MaskedText.Length);
        }
    }

    [Fact]
    public void Disabled_spans_have_no_effect()
    {
        const string source = "#line 30 \"current.cs\"\n#if false\n#line (broken\n#endif\nclass C {}";
        var result = ConditionalPreprocessor.Process(new(source, new(10, 0), []));
        Assert.False(result.HasErrors);
        Assert.Single(result.ExactLineMappings);
        Assert.Equal("current.cs", result.MapLocationExact(source.IndexOf("class", StringComparison.Ordinal)).File);
    }
    [Fact]
    public void Point_queries_retain_physical_columns_and_expose_logical_UTF16_columns()
    {
        const string source = "#line (20,5)-(22,12) 2 \"template.cs\"\r\n/*🧪*/ class C {}";
        using var document = CSharpParser.Parse(new(source, "CSharp10", "generated.cs", []));
        Assert.True(document.Accepted);
        int first = source.IndexOf("/*", StringComparison.Ordinal);
        int token = source.IndexOf("class", StringComparison.Ordinal);
        var mapping = Assert.Single(document.ExactLineMappings);
        Assert.Equal(new EnhancedLineSpan(19, 4, 21, 12, 2), mapping.MappedSpan);
        Assert.Equal(4, document.MapLocationExact(first).LogicalCharacter);
        var exact = document.MapLocationExact(token);
        Assert.Equal(7, exact.Character);
        Assert.Equal(9, exact.LogicalCharacter);
        Assert.Equal(9, document.MapLocation(token).LogicalCharacter);
        Assert.True(document.TryMapLocation(token, out var compatible));
        Assert.Equal(9, compatible!.LogicalCharacter);
        var mapped = document.MapSpanExact(new(first, 1));
        Assert.Equal(new MappedLinePosition(19, 4), mapped.Start);
        Assert.Equal(new MappedLinePosition(21, 12), mapped.End);
        Assert.Throws<ArgumentOutOfRangeException>(() => document.MapSpanExact(new(1, int.MaxValue)));
    }

    [Theory]
    [InlineData("#line default", false, 2)]
    [InlineData("#line hidden", true, 2)]
    [InlineData("#line 40", false, 39)]
    public void Ordinary_directives_end_the_enhanced_file_mapping(string next, bool hidden, int line)
    {
        string source = "#line (20,5)-(22,12) 2 \"template.cs\"\n" + next + "\nclass C {}";
        var result = ConditionalPreprocessor.Process(new(source, new(10, 0), []));
        var location = result.MapLocationExact(source.IndexOf("class", StringComparison.Ordinal));
        Assert.Null(location.File);
        Assert.Equal(line, (int)location.LogicalLine);
        Assert.Equal(hidden, location.Hidden);
        Assert.Equal(0, location.LogicalCharacter);
    }

    [Fact]
    public void Reprocessing_preserves_the_authored_span_and_relocates_physical_coordinates()
    {
        const string source = "// start\n\n#line (20,5)-(22,12) 2 \"template.cs\"\nclass C {}";
        var version = new Version(10, 0);
        var original = ConditionalPreprocessor.Process(new(source, version, []));
        const string prefix = "// extra\n";
        string edited = prefix + source;
        var incremental = ConditionalPreprocessor.Reprocess(original, new(edited, version, []),
            [new TextChange(0, 0, prefix.Length)], out bool spliced);
        Assert.True(spliced);
        var full = ConditionalPreprocessor.Process(new(edited, version, []));
        Assert.Equal(full.ExactLineMappings, incremental.ExactLineMappings);
        var originalMapping = Assert.Single(original.ExactLineMappings);
        var changedMapping = Assert.Single(incremental.ExactLineMappings);
        Assert.Equal(originalMapping.MappedSpan, changedMapping.MappedSpan);
        Assert.Equal(originalMapping.PhysicalLine + 1, changedMapping.PhysicalLine);
        int token = edited.IndexOf("class", StringComparison.Ordinal);
        Assert.Equal(full.MapSpanExact(new(token, 5)), incremental.MapSpanExact(new(token, 5)));
    }
    [Fact]
    public void Editing_a_directive_rebuilds_the_mapping()
    {
        const string source = "#line (20,5)-(22,12) 2 \"template.cs\"\nclass C {}";
        var version = new Version(10, 0);
        var original = ConditionalPreprocessor.Process(new(source, version, []));
        int position = source.IndexOf("22", StringComparison.Ordinal);
        string edited = source.Replace("22", "23", StringComparison.Ordinal);
        var incremental = ConditionalPreprocessor.Reprocess(original, new(edited, version, []),
            [new TextChange(position, 2, 2)], out bool spliced);
        Assert.False(spliced);
        Assert.Equal(22, Assert.Single(incremental.ExactLineMappings).MappedSpan!.EndLine);
    }
    [Fact]
    public void Incremental_edit_updates_hidden_numbered_mapping_after_an_enhanced_region()
    {
        const string source = "#line (20,5)-(22,12) \"template.cs\"\n#line 40\n// gap\n#line hidden\nclass C {}";
        var version = new Version(10, 0);
        var original = ConditionalPreprocessor.Process(new(source, version, []));
        int gap = source.IndexOf("// gap", StringComparison.Ordinal);
        string edited = source.Insert(gap, "\n");
        var incremental = ConditionalPreprocessor.Reprocess(original, new(edited, version, []),
            [new TextChange(gap, 0, 1)]);
        var full = ConditionalPreprocessor.Process(new(edited, version, []));
        Assert.Equal(full.ExactLineMappings, incremental.ExactLineMappings);
        int token = edited.IndexOf("class", StringComparison.Ordinal);
        Assert.Equal(full.MapSpanExact(new(token, 5)), incremental.MapSpanExact(new(token, 5)));
    }
}
