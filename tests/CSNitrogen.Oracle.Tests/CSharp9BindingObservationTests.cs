using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp9BindingObservationTests
{
    private const string ConditionalTypes = "interface I {} class A : I {} class B : I {} ";
    private const string Enumerator = "struct E { public int Current => 0; public bool MoveNext() => false; } ";
    private const string AsyncEnumerator =
        "struct E { public int Current => 0; public ValueTask<bool> MoveNextAsync() => new ValueTask<bool>(false); } ";

    [Theory]
    [InlineData("class C { System.Func<int,int,int> M() => (_, _) => 0; }")]
    [InlineData("class C { System.Func<int,int,int> M() => (int _, int _) => 0; }")]
    [InlineData("class C { System.Func<int,int,int> M() => delegate(int _, int _) { return 0; }; }")]
    [InlineData("delegate int D(ref int a, ref int b); class C { D M() => (ref int _, ref int _) => 0; }")]
    [InlineData("class C { System.Func<int,int,int> M(int _) => (_, _) => _; }")]
    [InlineData("class C { System.Func<int,int,int,int> M() => (@_, _, _) => _; }")]
    public void Repeated_bare_underscores_become_discards_in_csharp9(string source)
    {
        AssertCSharp9BindingChange(source, "CS8400");
    }

    [Theory]
    [InlineData("class C { System.Func<int,int> M() => _ => _; }", null)]
    [InlineData("class C { System.Func<int,int,int> M() => (_, x) => _ + x; }", null)]
    [InlineData("class C { System.Func<int,int,int> M() => (@_, _) => 0; }", "CS0100")]
    [InlineData("class C { System.Func<int,int,int> M() => (\\u005f, _) => 0; }", "CS0100")]
    [InlineData("class C { System.Func<int,int,int> M() => (_\\u00ad, _) => 0; }", "CS0100")]
    [InlineData("class C { System.Func<int,int,int> M() => (x, x) => 0; }", "CS0100")]
    public void Single_bare_underscores_and_other_names_keep_ordinary_binding(string source, string? error)
    {
        AssertUnchangedBinding(source, error);
    }

    [Fact]
    public void Discard_parameters_do_not_supply_a_name_in_the_body()
    {
        const string source = "class C { System.Func<int,int,int> M() => (_, _) => _; }";
        AssertSameParserSyntax(source);
        var current = ObserveWithoutSyntaxErrors(source, LanguageVersion.CSharp9);
        Assert.Contains(current.CompilationDiagnostics,
            d => d.Id == "CS0103" && d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("static (_, _) => 0")]
    [InlineData("static delegate(int _, int _) { return 0; }")]
    public void Discard_binding_also_applies_to_static_anonymous_functions(string function)
    {
        string source = $"class C {{ System.Func<int,int,int> M() => {function}; }}";
        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "static-discard.cs", []));
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var current = ObserveWithoutSyntaxErrors(source, LanguageVersion.CSharp9);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void The_conditional_conversion_uses_an_actual_target_type()
    {
        AssertCSharp9BindingChange(ConditionalTypes + "class C { I M(bool b, A a, B c) => b ? a : c; }", "CS8957");
        AssertUnchangedBinding(ConditionalTypes +
            "class C { void M(bool b, A a, B c) { var result = b ? a : c; } }", "CS0173");
    }

    [Theory]
    [InlineData("class B { public virtual object F() => null; } class D : B { public override string F() => null; }")]
    [InlineData("class B { public virtual object P => null; } class D : B { public override string P => null; }")]
    [InlineData("class B { public virtual object this[int i] => null; } class D : B { public override string this[int i] => null; }")]
    public void Covariant_overrides_use_existing_member_syntax(string source)
    {
        AssertCSharp9BindingChange(source, "CS8400");
    }

    [Fact]
    public void A_read_write_property_must_still_match_the_overridden_type()
    {
        AssertUnchangedBinding("class B { public virtual object P { get; set; } } " +
            "class D : B { public override string P { get; set; } }", "CS1715");
    }

    [Fact]
    public void Foreach_binding_can_find_an_extension_enumerator_in_csharp9()
    {
        const string source = "class Bag {} " + Enumerator +
            "static class Extensions { public static E GetEnumerator(this Bag bag) => new E(); } " +
            "class C { void M(Bag bag) { foreach (int i in bag) {} } }";
        AssertCSharp9BindingChange(source, "CS8400");
    }

    [Fact]
    public void Await_foreach_binding_can_find_an_extension_enumerator_in_csharp9()
    {
        const string source = "using System.Threading.Tasks; class Bag {} " + AsyncEnumerator +
            "static class Extensions { public static E GetAsyncEnumerator(this Bag bag) => new E(); } " +
            "class C { async Task M(Bag bag) { await foreach (int i in bag) {} } }";
        AssertCSharp9BindingChange(source, "CS8400");
    }

    [Fact]
    public void Instance_enumerator_lookup_still_precedes_extension_lookup()
    {
        const string source = "class Bag { public E GetEnumerator() => new E(); } " + Enumerator +
            "static class Extensions { public static string GetEnumerator(this Bag bag) => \"\"; } " +
            "class C { void M(Bag bag) { foreach (int i in bag) {} } }";
        AssertUnchangedBinding(source, null);
    }

    [Theory]
    [InlineData("class C { nint M(nint x) => x + 1; nuint N(nuint x) => x + 1U; }")]
    [InlineData("class C { const nint A = (nint)42; const nuint B = (nuint)42U; }")]
    [InlineData("class C { nint M() => (nint)(-1); }")]
    [InlineData("class C { nuint M(uint x) => checked((nuint)(x + 1)); }")]
    [InlineData("class C { unsafe int M() => sizeof(nint) + sizeof(nuint); }")]
    [InlineData("class C { unsafe nint* M(nint* p) => p; }")]
    [InlineData("class C { nint?[] M() => new nint?[1]; (nint, nuint) Pair(nint a, nuint b) => (a, b); }")]
    [InlineData("class C { nint[] values; System.IntPtr[] M() => values; }")]
    [InlineData("class C { bool M(object x) => x is nint; }")]
    [InlineData("class C { int M(int[] a, nint i) => a[i]; }")]
    public void Native_integer_spellings_reuse_syntax_and_bind_from_csharp9(string source)
    {
        AssertCSharp9BindingChange(source, "CS8400");
    }

    [Theory]
    [InlineData("class nint { public int Marker => 1; } class nuint { public int Marker => 2; } class C { int M(nint x, nuint y) => x.Marker + y.Marker; }", null)]
    [InlineData("using nint = System.String; using nuint = System.String; class C { string M(nint x, nuint y) => x.ToUpper() + y.ToLower(); }", null)]
    [InlineData("class C { int M(int nint, int nuint) => nint + nuint; }", null)]
    [InlineData("namespace N { public class nint {} } class C { N.nint M(N.nint x) => x; }", null)]
    [InlineData("class @nint {} class C { @nint M(@nint x) => x; }", null)]
    [InlineData("class C { @nint M(@nint x) => x; @nuint N(@nuint x) => x; }", "CS0246")]
    [InlineData("class C { global::nint M(global::nint x) => x; }", "CS0400")]
    public void Native_integer_spellings_still_participate_in_ordinary_name_lookup(string source, string? error)
    {
        AssertUnchangedBinding(source, error);
    }

    [Fact]
    public void A_parenthesized_native_integer_spelling_before_minus_has_the_named_expression_shape()
    {
        const string source = "class C { int M(int nint) => (nint)-1; }";
        AssertUnchangedBinding(source, null);
        var observed = ObserveWithoutSyntaxErrors(source, LanguageVersion.CSharp9);
        var subtraction = Assert.Single(observed.Tree.GetRoot().DescendantNodes(), n => n.IsKind(SyntaxKind.SubtractExpression));
        Assert.Equal("(nint)-1", subtraction.ToString());

        using var parsed = CSharpParser.Parse(new(source, "CSharp9", "native-integer.cs", []));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => SubtractExpressionExpression.Is(tree, index));
        Assert.Equal("(nint)-1", tree.GetText(n).ToString());
        Assert.DoesNotContain(Enumerable.Range(0, tree.NodeCount), index => CastExpressionExpression.Is(tree, index));
    }

    [Theory]
    [InlineData("const nint N = (nint)2147483648L;")]
    [InlineData("const nuint N = (nuint)4294967296UL;")]
    public void Native_integer_constant_range_is_checked_during_binding(string declaration)
    {
        string source = $"class C {{ {declaration} }}";
        AssertSameParserSyntax(source);
        var current = ObserveWithoutSyntaxErrors(source, LanguageVersion.CSharp9);
        Assert.Contains(current.CompilationDiagnostics,
            d => d.Id == "CS0133" && d.Severity == DiagnosticSeverity.Error);
    }

    private static void AssertCSharp9BindingChange(string source, string priorDiagnostic)
    {
        AssertSameParserSyntax(source);
        var prior = ObserveWithoutSyntaxErrors(source, LanguageVersion.CSharp8);
        var current = ObserveWithoutSyntaxErrors(source, LanguageVersion.CSharp9);
        Assert.True(prior.Tree.GetRoot().IsEquivalentTo(current.Tree.GetRoot()));
        Assert.Contains(prior.CompilationDiagnostics,
            d => d.Id == priorDiagnostic && d.Severity == DiagnosticSeverity.Error);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    private static void AssertUnchangedBinding(string source, string? error)
    {
        AssertSameParserSyntax(source);
        foreach (var version in new[] { LanguageVersion.CSharp8, LanguageVersion.CSharp9 })
        {
            var observed = ObserveWithoutSyntaxErrors(source, version);
            if (error is null)
                Assert.DoesNotContain(observed.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
            else
                Assert.Contains(observed.CompilationDiagnostics, d => d.Id == error && d.Severity == DiagnosticSeverity.Error);
        }
    }

    private static Observation ObserveWithoutSyntaxErrors(string source, LanguageVersion version)
    {
        var observed = Oracle.Observe(source, version);
        Assert.DoesNotContain(observed.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        return observed;
    }

    private static void AssertSameParserSyntax(string source)
    {
        using var prior = CSharpParser.Parse(new(source, "CSharp8", "binding.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp9", "binding.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.Equal(prior.Tree.NodeCount, current.Tree.NodeCount);
        for (int n = 0; n < prior.Tree.NodeCount; n++)
        {
            Assert.Equal(prior.Tree.Parent(n), current.Tree.Parent(n));
            Assert.Equal(prior.Tree.Span(n), current.Tree.Span(n));
            Assert.Equal(prior.Tree.Language!.GetKindName(prior.Tree.Kind(n)),
                current.Tree.Language!.GetKindName(current.Tree.Kind(n)));
        }
    }
}
