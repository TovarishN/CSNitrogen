using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14InstanceOperatorTests
{
    [Theory]
    [InlineData("class C { public void operator ++() {} }")]
    [InlineData("struct C { public readonly void operator --() {} }")]
    [InlineData("record C { public void operator +=(int x) {} }")]
    [InlineData("ref struct C { public void operator >>>=(int n) {} }")]
    [InlineData("class C { public void operator +=(int x=0) {} public void operator checked +=(int x) {} }")]
    [InlineData("class C { public extern void operator ++(); }")]
    [InlineData("interface I { void operator ++(); public void operator +=(int n) {} }")]
    [InlineData("interface I { void operator ++(); } class C : I { void I.operator ++() {} }")]
    [InlineData("class C { public virtual void operator ++() {} } class D : C { public override void operator ++() {} }")]
    [InlineData("abstract class C { public abstract void operator +=(int x); } class D : C { public sealed override void operator +=(int x) {} }")]
    public void Ordinary_instance_operators_start_in_csharp14(string source)
    {
        using var prior = Parse(source, "CSharp13");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp14");
        AssertAccepted(current);
    }

    [Theory]
    [InlineData("static class C { public void operator ++() {} }")]
    [InlineData("class C { private void operator ++() {} }")]
    [InlineData("interface I { private void operator ++() {} }")]
    [InlineData("class C { public static void operator ++() {} }")]
    [InlineData("class C { public void operator +=() {} }")]
    [InlineData("class C { public void operator ++(int n) {} }")]
    [InlineData("class C { public void operator +=(ref int n) {} }")]
    [InlineData("class C { public void operator +=(ref readonly int n) {} }")]
    [InlineData("class C { public void operator checked <<=(int n) {} }")]
    [InlineData("class C { public void operator ++(); }")]
    [InlineData("class C { public extern void operator ++() {} }")]
    [InlineData("class C { public readonly void operator ++() {} }")]
    [InlineData("class C { public abstract void operator ++(); }")]
    [InlineData("interface I { void operator ++(); } class C : I { public void I.operator ++() {} }")]
    public void Invalid_instance_operator_declarations_report_issues(string source)
    {
        using var current = Parse(source, "CSharp14");
        Assert.False(current.Accepted);
        Assert.NotEmpty(current.Issues);
    }

    [Fact]
    public void Ordinary_and_extension_operators_can_be_selected_independently()
    {
        const string ordinary = "class C { public void operator ++() {} }";
        const string extension = "static class E { extension(C c) { public void operator ++() {} } }";
        var builder = CSharp13Composition.CreateBuilder().Add(InstanceOperatorSyntaxModule.Instance);
        var ordinaryOnly = builder.Add(OrdinaryInstanceOperatorsModule.Instance).Build();
        using var ordinaryResult = ordinaryOnly.Parse(ordinary, CSharp13Composition.Start);
        using var extensionResult = ordinaryOnly.Parse(extension, CSharp13Composition.Start);
        Assert.True(ordinaryResult.Success && !ordinaryResult.HasErrors);
        Assert.True(!extensionResult.Success || extensionResult.HasErrors);

        var extensionOnly = CSharp13Composition.CreateBuilder().Add(InstanceOperatorSyntaxModule.Instance)
            .Add(ExtensionMembersModule.Instance).Add(ExtensionOperatorsModule.Instance).Build();
        using var disabledOrdinary = extensionOnly.Parse(ordinary, CSharp13Composition.Start);
        using var enabledExtension = extensionOnly.Parse(extension, CSharp13Composition.Start);
        Assert.True(!disabledOrdinary.Success || disabledOrdinary.HasErrors);
        Assert.True(enabledExtension.Success && !enabledExtension.HasErrors);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp14").Profile);
        Assert.DoesNotContain("csharp-14.0.user-defined-compound-assignment-operators", profile.MissingFeatures);
    }

    [Fact]
    public void Editing_an_ordinary_operator_matches_a_fresh_parse()
    {
        const string before = "class C { public void operator +=(int n) {} public void M() {} }";
        const string after = "class C { public void operator checked +=(int n) {} public void M() {} }";
        var request = new ParseRequest(after, "CSharp14", "instance-operators.cs", []);
        using var original = CSharpParser.ParseIncremental(request with { Source = before });
        using var changed = CSharpParser.Reparse(original, request, [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(request);
        AssertAccepted(original);
        AssertAccepted(changed);
        AssertAccepted(fresh);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "instance-operators.cs", []));

    private static void AssertAccepted(ParseDocument document)
    {
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        Assert.DoesNotContain("Ambiguous", SyntaxDumper.Dump(document.Tree));
    }
}
