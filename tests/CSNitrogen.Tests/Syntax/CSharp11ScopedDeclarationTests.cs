using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11ScopedDeclarationTests
{
    [Theory]
    [InlineData("class C { void M(scoped ref int x, scoped in int y, scoped out int z, scoped System.Span<int> s) { z = x + y; } }")]
    [InlineData("static class C { static void M(this scoped System.Span<int> x) {} }")]
    [InlineData("static class C { static void M(this scoped ref int x) {} }")]
    [InlineData("static class C { static void M(this scoped in int x) {} }")]
    [InlineData("class C { void M(scoped in int x = default) {} }")]
    [InlineData("class C { void M() { void Local(scoped ref int x) {} } }")]
    [InlineData("class C { int this[scoped in int x] => x; }")]
    [InlineData("delegate void D(scoped ref int a);")]
    [InlineData("delegate void D(scoped ref int a); class C { D M = delegate(scoped ref int a) {}; }")]
    [InlineData("delegate void D(scoped ref int a); class C { D M = (scoped ref int a) => {}; }")]
    [InlineData("delegate void D(scoped ref int a); class C { D M = ([A] scoped ref int a) => {}; } class A : System.Attribute {}")]
    [InlineData("struct S { public static S operator +(in S a, S b) => a; public static S operator checked +(scoped in S a, S b) => a; }")]
    [InlineData("class C { void M(System.Span<int> p) { scoped System.Span<int> s = p; scoped var x = p; } }")]
    [InlineData("class C { void M() { scoped System.Span<int> s; } }")]
    [InlineData("class C { void M(ref int p) { scoped ref int x = ref p; scoped ref readonly int y = ref p; } }")]
    [InlineData("class C { void M(ref int p, System.Span<int> s) { for (scoped ref int i=ref p; i<10; i++) {} for (scoped var x=s; false;) {} } }")]
    [InlineData("ref struct R {} class E { public E GetEnumerator() => this; public bool MoveNext()=>false; public R Current => default; static void M(E e) { foreach (scoped R r in e) {} } }")]
    [InlineData("class C { void M(System.Span<int> s) { foreach (scoped ref int x in s) {} foreach (scoped ref readonly int y in s) {} } }")]
    [InlineData("ref struct R { public void Dispose() {} } class C { void M(R p) { using (scoped R s = p) {} using scoped R r = p; } }")]
    [InlineData("ref struct S {} class C { void F(out S x) { x = default; } void M() { F(out scoped S s); F(out scoped var t); } }")]
    [InlineData("ref struct R {} class C { public void Deconstruct(out R r, out int x) { r=default; x=0; } void M() { (scoped R r, int x) = this; } }")]
    [InlineData("ref struct R {} class E { public void Deconstruct(out R r, out int x) { r=default; x=0; } static void M(E[] e) { foreach ((scoped R r, int x) in e) {} } }")]
    [InlineData("class C { void M(System.Span<int> p) { sc\\u006fped System.Span<int> s = p; } }")]
    [InlineData("struct S { public static S operator +(S a, S b) { void Local(scoped ref int x) {} return a; } }")]
    public void Scoped_annotations_start_at_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { void M(ref scoped int x) {} }")]
    [InlineData("static class C { static void M(scoped ref this int x) {} }")]
    [InlineData("class C { void M(scoped ref int x = default) {} }")]
    [InlineData("class C { void M(scoped params int[] x) {} }")]
    [InlineData("class C { void M(params scoped int[] x) {} }")]
    [InlineData("class C { void M(scoped int x) {} }")]
    [InlineData("class C { void M() { scoped string x; } }")]
    [InlineData("class C { void M() { scoped int[] x; } }")]
    [InlineData("class C { void M(System.Span<int> s) { foreach (scoped int x in s) {} } }")]
    [InlineData("class C { void M() { for (scoped ref int x; false;) {} } }")]
    [InlineData("class C { void M() { scoped ref int x; } }")]
    [InlineData("ref struct S { scoped ref int F; }")]
    [InlineData("ref struct S { scoped ref int P => throw null; }")]
    [InlineData("ref struct R {} class C { static void F(out R x) { x = default; } void M() { F(out scoped R _); } }")]
    [InlineData("struct S { public static S operator +(scoped ref S a, S b) => a; }")]
    [InlineData("struct S { public static S operator +(in S a, S b) => a; public static S operator checked +(scoped ref S a, S b) => a; }")]
    [InlineData("class C { async System.Threading.Tasks.Task M(scoped ref int x) {} }")]
    [InlineData("class C { System.Collections.Generic.IEnumerable<int> M(scoped in int x) { yield return x; } }")]
    [InlineData("ref struct R {} class C { public void Deconstruct(out R r, out int x) { r=default; x=0; } void M() { (scoped R _, int x) = this; } }")]
    [InlineData("class C { void M(sc\\u006fped System.Span<int> p) {} }")]
    [InlineData("class C { void M(ref int p) { sc\\u006fped ref int x = ref p; } }")]
    [InlineData("class C { void M(System.Span<int> p) { for (sc\\u006fped System.Span<int> x = p; false;) {} } }")]
    [InlineData("class C { void M(System.Span<int> p) { sc\\u200doped System.Span<int> x = p; } }")]
    [InlineData("ref struct R { public void Dispose() {} } class C { void M(R p) { using (sc\\u006fped R x = p) {} } }")]
    [InlineData("class C { static async System.Threading.Tasks.Task M(scoped System.Span<int> s) {} }")]
    [InlineData("class C { void M(scoped int? x) {} }")]
    [InlineData("class C { void M(scoped int[]? x) {} }")]
    [InlineData("class C { void M(scoped (int, int)? x) {} }")]
    public void Invalid_scoped_positions_are_rejected(string source)
    {
        using var parsed = Parse(source, "CSharp11");
        Assert.False(parsed.Accepted);
    }

    [Theory]
    [InlineData("class scoped {}")]
    [InlineData("class C<scoped> {}")]
    [InlineData("using scoped = System.Int32; class C {}")]
    [InlineData("global using scoped = System.Int32; class C {}")]
    public void Scoped_is_a_restricted_type_or_using_alias_name_from_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        using var current = Parse(source, "CSharp11");
        Assert.False(current.Accepted);
    }

    [Theory]
    [InlineData("using @scoped = System.Span<int>; class C { void M(@scoped s, scoped @scoped t) { @scoped x = s; } }")]
    [InlineData("ref struct @scoped {} class C { void M(@scoped p) { scoped @scoped x = p; } }")]
    [InlineData("class C { int scoped; void M(int scoped) { this.scoped = scoped; } }")]
    [InlineData("namespace scoped { class C {} }")]
    [InlineData("class C { void F(out int x) { x = 0; } void M() { int scoped; F(out scoped); } }")]
    [InlineData("class C { void M() { for (int scoped=0; scoped<1; scoped++) {} } }")]
    [InlineData("ref struct R {} class C { static void F(out R x) { x = default; } void M() { F(out scoped R @_); } }")]
    [InlineData("class sc\\u200doped {}")]
    [InlineData("using sc\\u200doped = System.Int32; class C {}")]
    [InlineData("ref struct R {} class C { static void F(out R x) { x = default; } void M() { F(out scoped R _\u200c); } }")]
    [InlineData("class sc\\u006fped {}")]
    [InlineData("using sc\\u006fped = System.Int32; class C {}")]
    [InlineData("ref struct R {} class C { static void F(out R x) { x = default; } void M() { F(out scoped R \\u005f); } }")]
    public void Scoped_remains_an_identifier_in_other_positions(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
    }

    [Fact]
    public void Scoped_parameters_preserve_the_ref_mode_and_type_views()
    {
        const string source = "static class C { static void M(this scoped /* keep */ in int x, int scoped) {} }";
        using var document = Parse(source, "CSharp14");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var parameters = Enumerable.Range(0, tree.NodeCount)
            .Where(n => FixedParameterNode.Is(tree, n)).Select(n => FixedParameterNode.Create(tree, n)).ToArray();
        Assert.Equal(2, parameters.Length);
        Assert.True(parameters[0].Receiver.HasValue);
        Assert.True(parameters[0].Scope.HasValue);
        Assert.False(parameters[1].Scope.HasValue);
        Assert.Equal("scoped", tree.GetText(parameters[0].Scope.Value.Index).ToString());
        Assert.Equal("in", tree.GetText(parameters[0].Mode.Value.Index).ToString());
        Assert.Equal("int", tree.GetText(parameters[0].Type.Index).ToString());
        Assert.Equal("x", tree.GetText(parameters[0].Name.Index).ToString());
        Assert.Equal("scoped", tree.GetText(parameters[1].Name.Index).ToString());
        Assert.Contains("csharp11.scoped-declarations", Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile).Features);
    }

    [Fact]
    public void Composing_scoped_declarations_does_not_replace_the_parameter_start_rule()
    {
        const string source = "public delegate void D(scoped ref int p);";
        var builder = CSharp10Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        using var current = builder.Add(ScopedDeclarationsModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(current.Success && !current.HasErrors);
    }

    [Theory]
    [InlineData("class C { static async System.Threading.Tasks.Task M() { scoped System.Span<int> s = default; } }")]
    [InlineData("scoped System.Span<int> s = default; await System.Threading.Tasks.Task.Yield();")]
    [InlineData("ref struct R { public System.Threading.Tasks.ValueTask DisposeAsync() => default; } class C { static async System.Threading.Tasks.Task M() { await using scoped R r = default; } }")]
    [InlineData("ref struct R {} class E { public E GetAsyncEnumerator() => this; public System.Threading.Tasks.ValueTask<bool> MoveNextAsync()=>default; public R Current => default; static async System.Threading.Tasks.Task M(E e) { await foreach (scoped R r in e) {} } }")]
    [InlineData("ref struct R {} class E { public void Deconstruct(out R r, out int x) { r=default; x=0; } public E GetAsyncEnumerator() => this; public System.Threading.Tasks.ValueTask<bool> MoveNextAsync()=>default; public E Current => this; static async System.Threading.Tasks.Task M(E e) { await foreach ((scoped R r, int x) in e) {} } }")]
    [InlineData("class E { static int x; public E GetAsyncEnumerator() => this; public System.Threading.Tasks.ValueTask<bool> MoveNextAsync()=>default; public ref int Current => ref x; static async System.Threading.Tasks.Task M(E e) { await foreach (scoped ref int r in e) {} } }")]
    public void Scoped_locals_in_async_functions_require_csharp13(string source)
    {
        using var prior = Parse(source, "CSharp12");
        using var current = Parse(source, "CSharp13");
        Assert.False(prior.Accepted);
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Fact]
    public void A_scoped_value_local_can_be_used_before_yield_in_csharp11()
    {
        const string source = "class C { System.Collections.Generic.IEnumerable<int> M() { scoped System.Span<int> s = default; yield return s.Length; } }";
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "scoped.cs", []));
}
