using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

/// <summary>
/// The <c>scan(ParameterArrayKeyword)</c> test of <c>Attributes.ngr</c> rejects the parameter-array
/// alternative of a list without <c>params</c>, so the list is parsed once. It must accept every list
/// that ends in a parameter array, whatever its attributes, default values and literals hold.
/// </summary>
public class ParameterScanTests
{
    [Theory]
    [InlineData("void M(params int[] xs) { }")]
    [InlineData("void M(int a, params int[] xs) { }")]
    [InlineData("void M([A(\")\")] int a, [B] params int[] xs) { }")]
    [InlineData("void M(string s = \")\", params object[] xs) { }")]
    [InlineData("void M(char c = ')', params object[] xs) { }")]
    [InlineData("void M(string s = @\")\"\"\", params object[] xs) { }")]
    [InlineData("void M(string s = $\"{(1)})\", params object[] xs) { }")]
    [InlineData("void M(string s = \"\"\" ) \"\"\", params object[] xs) { }")]
    [InlineData("void M(int a /* ) */, params int[] xs) { }")]
    [InlineData("void M(params System.Collections.Generic.List<int> xs) { }")]
    [InlineData("void M(params scoped System.ReadOnlySpan<int> xs) { }")]
    [InlineData("void M(params string?[]? xs) { }")]
    [InlineData("public int this[int i, params int[] rest] => i;")]
    public void Lists_with_a_parameter_array_still_parse(string member)
    {
        using var parsed = Parse(member);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.True(Count(parsed, "ParameterArray") + Count(parsed, "NamedParamsParameter")
            + Count(parsed, "AnnotatedParameterArray") + Count(parsed, "ScopedParamsParameter") == 1);
    }

    [Theory]
    [InlineData("void M() { }")]
    [InlineData("void M(int a, int b) { }")]
    [InlineData("void M(int b, string s = \"params\") { }")]
    [InlineData("void M([Params] int a) { }")]
    [InlineData("void M(int paramsCount) { }")]
    [InlineData("public int this[int i] => i;")]
    public void Lists_without_one_parse_their_fixed_parameters(string member)
    {
        using var parsed = Parse(member);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.Equal(0, Count(parsed, "ParameterArray"));
    }

    [Theory]
    [InlineData("CSharp1")]
    [InlineData("CSharp15")]
    public void Every_profile_applies_the_parameter_scan(string profile)
    {
        using var array = Parse("void M(int a, params int[] xs) { }", profile);
        Assert.True(array.Accepted, string.Join(" | ", array.Issues));
        Assert.Equal(1, Count(array, "ParameterArray"));
        using var fixedOnly = Parse("void M(int a, int b) { }", profile);
        Assert.True(fixedOnly.Accepted, string.Join(" | ", fixedOnly.Issues));
        Assert.Equal(2, Count(fixedOnly, "FixedParameter"));
    }

    private static ParseDocument Parse(string member, string profile = "CSharp15") =>
        CSharpParser.Parse(new($"class C {{ {member} }}", profile, "parameter-scan.cs", []));

    /// <summary>The number of nodes whose kind name ends with <paramref name="kind"/>, the name without its module.</summary>
    private static int Count(ParseDocument parsed, string kind)
    {
        var tree = parsed.Tree;
        return Enumerable.Range(0, tree.NodeCount).Count(node =>
            tree.Language!.GetKindName(tree.Kind(node)) is { } name
            && (name == kind || name.EndsWith("." + kind, StringComparison.Ordinal)));
    }
}
