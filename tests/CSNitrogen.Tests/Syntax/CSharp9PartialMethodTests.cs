using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9PartialMethodTests
{
    [Theory]
    [InlineData("partial class C { public partial int M(); public partial int M() => 1; }")]
    [InlineData("partial class C { internal partial bool M(out int x); internal partial bool M(out int x) { x = 1; return true; } }")]
    [InlineData("partial struct S { private partial void M(); private partial void M() {} }")]
    [InlineData("partial class C { protected virtual partial int M(); protected virtual partial int M() => 1; }")]
    [InlineData("class B { public virtual int M() => 0; } partial class C : B { public override partial int M(); public override partial int M() => 1; }")]
    [InlineData("partial class C { static int field; private static partial ref int M(); private static partial ref int M() { return ref field; } }")]
    [InlineData("partial interface I { private partial int M(); private partial int M() => 1; }")]
    [InlineData("partial interface I { public new partial int M(); public new partial int M() => 1; }")]
    [InlineData("partial interface I { public virtual partial int M(); public virtual partial int M() => 1; }")]
    [InlineData("partial struct S { private readonly partial void M(); private readonly partial void M() {} }")]
    [InlineData("partial class C { private protected partial void M(); private protected partial void M() {} }")]
    [InlineData("partial class C { public static partial int M(); [System.Runtime.InteropServices.DllImport(\"test\")] public static extern partial int M(); }")]
    public void Expanded_partial_method_headers_start_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp9", "CSharp14" })
        {
            using var current = Parse(source, profile);
            Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        }
    }

    [Theory]
    [InlineData("partial class C { partial int M(); }")]
    [InlineData("partial class C { partial void M(out int x); }")]
    [InlineData("partial class C { virtual partial void M(); }")]
    [InlineData("partial class C { public abstract partial int M(); }")]
    [InlineData("class C { public partial int M(); }")]
    [InlineData("partial class C { partial public int M(); }")]
    [InlineData("partial class C { public private partial int M(); }")]
    [InlineData("partial class C { public partial partial int M(); }")]
    [InlineData("interface I { int M(); } partial class C : I { partial int I.M(); }")]
    [InlineData("partial class C { public static extern partial int M() => 0; }")]
    [InlineData("partial class C { public partial ref void M(); }")]
    [InlineData("partial interface I { new partial void M(); }")]
    [InlineData("partial class C { public sealed partial void M(); public sealed partial void M() {} }")]
    [InlineData("partial class C { private virtual partial void M(); private virtual partial void M() {} }")]
    [InlineData("partial class C { public static virtual partial void M(); public static virtual partial void M() {} }")]
    [InlineData("partial struct S { public virtual partial void M(); public virtual partial void M() {} }")]
    [InlineData("sealed partial class C { public virtual partial void M(); public virtual partial void M() {} }")]
    public void Invalid_partial_method_headers_have_source_diagnostics(string source)
    {
        using var current = Parse(source, "CSharp9");
        Assert.False(current.Accepted);
        Assert.NotEmpty(current.Issues);
    }

    [Theory]
    [InlineData("partial class C { static partial void M(); }")]
    [InlineData("partial struct S { partial void M(); partial void M() {} }")]
    [InlineData("partial interface I { static partial void M(); }")]
    [InlineData("partial class C { private partial int M(); }")]
    public void Parsing_leaves_pairing_and_erasure_to_binding(string source)
    {
        using var current = Parse(source, "CSharp9");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Fact]
    public void Partial_remains_an_ordinary_type_name()
    {
        const string source = "class @partial {} class C { partial M() => new partial(); }";
        using var current = Parse(source, "CSharp9");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.DoesNotContain(Enumerable.Range(0, current.Tree.NodeCount),
            n => ExtendedPartialMethodModifierModifier.Is(current.Tree, n));
    }

    [Fact]
    public void The_extended_modifier_composes_over_csharp8()
    {
        const string source = "partial class C { public partial int M(); }";
        var builder = CSharp8Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(ExtendedPartialMethodsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        Assert.Single(Enumerable.Range(0, current.Tree.NodeCount), n => ExtendedPartialMethodModifierModifier.Is(current.Tree, n));
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.extended-partial-methods", profile.Features);
        Assert.DoesNotContain("csharp-9.0.partial-methods-with-returned-values", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "partial-methods.cs", []));
}
