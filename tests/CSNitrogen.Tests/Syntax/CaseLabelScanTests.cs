using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

/// <summary>
/// The <c>scan(ConstantCaseLabel)</c> test of <c>Statements.ngr</c> sends a <c>case</c> label whose
/// value is a plain dotted name straight to the constant label. It must never skip the pattern labels
/// for a label that one of them parses.
/// </summary>
public class CaseLabelScanTests
{
    private static readonly string[] PatternLabels =
        ["PatternSwitchLabel", "GuardedConstantSwitchLabel", "RecursivePatternSwitchLabel", "TypePatternSwitchLabel"];

    [Theory]
    [InlineData("case A:")]
    [InlineData("case A.B.C:")]
    [InlineData("case A /* : */ . B // x\n :")]
    [InlineData("case _A1.B_2:")]
    [InlineData("case Kind.Plus: case Kind.Minus:")]
    [InlineData("case @int:")]
    [InlineData("case 1:")]
    [InlineData("case \"a\":")]
    [InlineData("case null:")]
    [InlineData("case A.B + 1:")]
    [InlineData("case global::A.B:")]
    [InlineData("case A<int>.B:")]
    public void Constant_labels_parse_as_the_constant_label(string labels)
    {
        using var parsed = Parse(labels);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(0, PatternLabels.Sum(kind => Count(parsed, kind)));
    }

    [Theory]
    [InlineData("case int:")]
    [InlineData("case string:")]
    [InlineData("case int x:")]
    [InlineData("case var x:")]
    [InlineData("case A.B x:")]
    [InlineData("case A.B _:")]
    [InlineData("case A when b:")]
    [InlineData("case A.B when b:")]
    [InlineData("case A or B:")]
    [InlineData("case A.B and not A.C:")]
    [InlineData("case not null:")]
    [InlineData("case > 5:")]
    [InlineData("case A.B { }:")]
    [InlineData("case A.B():")]
    [InlineData("case (1, 2):")]
    [InlineData("case [1, ..]:")]
    [InlineData("case System.String s:")]
    public void Pattern_labels_still_parse_as_patterns(string label)
    {
        using var parsed = Parse(label);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(1, PatternLabels.Sum(kind => Count(parsed, kind)));
    }

    [Theory]
    [InlineData("CSharp1")]
    [InlineData("CSharp7")]
    [InlineData("CSharp15")]
    public void Every_profile_parses_a_constant_name_label(string profile)
    {
        using var parsed = Parse("case A.B: case C:", profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(3, Count(parsed, "SwitchLabel"));
    }

    private static ParseDocument Parse(string labels, string profile = "CSharp15") =>
        CSharpParser.Parse(new($"class C {{ void M(object o, bool b) {{ switch (o) {{ {labels} break; default: break; }} }} }}",
            profile, "case-label-scan.cs", []));

    /// <summary>The number of nodes whose kind name is <paramref name="kind"/>, the name without its module.</summary>
    private static int Count(ParseDocument parsed, string kind)
    {
        var tree = parsed.Tree;
        return Enumerable.Range(0, tree.NodeCount).Count(node =>
            tree.Language!.GetKindName(tree.Kind(node)) is { } name
            && (name == kind || name.EndsWith("." + kind, StringComparison.Ordinal)));
    }
}
