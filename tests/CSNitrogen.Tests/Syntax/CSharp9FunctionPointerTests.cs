using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9FunctionPointerTests
{
    [Theory]
    [InlineData("unsafe class C { delegate*<void> P; }")]
    [InlineData("unsafe class C { delegate* managed<int, void> P; }")]
    [InlineData("unsafe class C { delegate* unmanaged<void> P; }")]
    [InlineData("unsafe class C { delegate* unmanaged[Cdecl, SuppressGCTransition]<int, int> P; }")]
    [InlineData("unsafe class C { delegate*<ref int, out int, in int, ref readonly int> P; }")]
    [InlineData("unsafe class C { delegate*<delegate*<void>, void*> P; }")]
    [InlineData("unsafe class C { delegate*<void>* P; delegate*<void>[] Array; }")]
    [InlineData("unsafe class C { delegate*<void> M(void* p) => (delegate*<void>)p; }")]
    [InlineData("unsafe class C { delegate*<void>* M(void* p) => (delegate*<void>*)p; }")]
    [InlineData("unsafe class C { delegate*<void>[] M(object p) => (delegate*<void>[])p; }")]
    [InlineData("unsafe class C { int M() => sizeof(delegate*<int, void>); }")]
    [InlineData("unsafe class C { void M() { delegate*<void>* p = stackalloc delegate*<void>[2]; } }")]
    [InlineData("class C { static int F(int x) => x + 1; unsafe int M(int x) { delegate*<int, int> p = &F; return p(x); } }")]
    [InlineData("unsafe class C { System.Type M() => typeof(delegate*<void>); }")]
    [InlineData("unsafe class C { void M(delegate*<void>[] a) { fixed (delegate*<void>* p = a) { } } }")]
    [InlineData("unsafe class C { delegate /*gap*/ * < int, void > P; }")]
    [InlineData("unsafe class C { delegate*<void>[] M() => new delegate*<void>[5]; }")]
    [InlineData("unsafe class C { delegate*<void>[]? M() => (delegate*<void>[]?)null; }")]
    [InlineData("unsafe class C { int M() => sizeof(delegate*<void>[]?); }")]
    [InlineData("unsafe static class E { public static int M(this delegate*<void>[] p) => p.Length; }")]
    [InlineData("unsafe class C { bool M(object x) => x is delegate*<void>[] p; }")]
    [InlineData("class ref\\u0049nt {} class in\\u0056alue {} class out\\u0056alue {} unsafe class C { delegate*<ref\\u0049nt, in\\u0056alue, out\\u0056alue, void> P; }")]
    [InlineData("class void\\u0046oo {} class readonly\\u0050ayload {} unsafe class C { delegate*<ref void\\u0046oo> P; delegate*<ref readonly\\u0050ayload> Q; }")]
    public void Function_pointer_types_start_in_csharp9(string source)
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
    [InlineData("delegate*<>")]
    [InlineData("delegate*<int,>")]
    [InlineData("delegate*<void, int>")]
    [InlineData("delegate*<ref void>")]
    [InlineData("delegate*<out int>")]
    [InlineData("delegate*<int x, void>")]
    [InlineData("delegate*<params int[], void>")]
    [InlineData("delegate* unmanaged[]<void>")]
    [InlineData("delegate* managed[Cdecl]<void>")]
    public void Invalid_signatures_are_rejected(string signature)
    {
        using var parsed = Parse($"unsafe class C {{ {signature} P; }}", "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_typed_signature_keeps_conventions_parameters_and_return_separate()
    {
        const string source = "unsafe class C { delegate* unmanaged[Cdecl, SuppressGCTransition]<in int, out long, ref readonly int> P; }";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => FunctionPointerTypeNode.Is(tree, index));
        var signature = FunctionPointerTypeNode.Create(tree, n);
        Assert.True(signature.Convention.HasValue);
        Assert.Equal("unmanaged[Cdecl, SuppressGCTransition]", tree.GetText(signature.Convention.Value.Index).ToString());

        Assert.True(signature.Parameters.HasValue);
        var parameters = signature.Parameters.Value.Items;
        Assert.Equal(2, parameters.Count);
        Assert.Equal("in", tree.GetText(parameters[0].Modifier.Value.Index).ToString());
        Assert.Equal("int", tree.GetText(parameters[0].Type.Index).ToString());
        Assert.Equal("out", tree.GetText(parameters[1].Modifier.Value.Index).ToString());
        Assert.Equal("long", tree.GetText(parameters[1].Type.Index).ToString());
        Assert.Equal("ref readonly", tree.GetText(signature.Return.Modifier.Value.Index).ToString());
        Assert.Equal("int", tree.GetText(signature.Return.Type.Index).ToString());
    }

    [Fact]
    public void A_return_only_signature_has_no_parameters()
    {
        using var parsed = Parse("unsafe class C { delegate*<void> P; }", "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => FunctionPointerTypeNode.Is(tree, index));
        var signature = FunctionPointerTypeNode.Create(tree, n);
        Assert.False(signature.Parameters.HasValue);
        Assert.False(signature.Convention.HasValue);
        Assert.Equal("void", tree.GetText(signature.Return.Type.Index).ToString());
    }

    [Fact]
    public void Function_pointers_compose_with_the_existing_unsafe_module()
    {
        const string source = "unsafe class C { delegate*<int, void> P; }";
        var builder = CSharp8Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(FunctionPointersModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.function-pointers", profile.Features);
        Assert.DoesNotContain("csharp-9.0.function-pointers", profile.MissingFeatures);
    }

    [Theory]
    [InlineData("unsafe class C { bool M(object x) => x is delegate*<void> p; }", "CSN2075")]
    [InlineData("unsafe class C { bool M(object x) => x switch { delegate*<void> => true, _ => false }; }", "CSN2075")]
    [InlineData("unsafe static class E { public static void M(this delegate*<void> p) {} }", "CSN2032")]
    [InlineData("unsafe class C { void M<T>() where T : delegate*<void> {} }", "CSN2010")]
    [InlineData("unsafe class C { void M() { static extern async System.Threading.Tasks.Task F(delegate*<void> p); } }", "CSN2052")]
    public void Bare_function_pointer_types_share_ordinary_pointer_restrictions(string source, string code)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.Contains(parsed.Issues, issue => issue.Code == code);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "function-pointers.cs", []));
}
