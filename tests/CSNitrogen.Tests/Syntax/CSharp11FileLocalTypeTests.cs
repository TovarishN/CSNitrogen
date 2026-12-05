using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11FileLocalTypeTests
{
    [Theory]
    [InlineData("file class C {}")]
    [InlineData("namespace N { file readonly struct S {} }")]
    [InlineData("namespace N; file interface I {}")]
    [InlineData("file enum E { A }")]
    [InlineData("file delegate void D();")]
    [InlineData("file record R(int X);")]
    [InlineData("file record class R(int X);")]
    [InlineData("file readonly partial record struct R(int X);")]
    [InlineData("[A] file sealed class C {} class A : System.Attribute {}")]
    [InlineData("file ref struct S {}")]
    [InlineData("file partial class C {} file partial class C {}")]
    public void File_modifier_is_typed_in_csharp11_and_unavailable_in_csharp10(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);

        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(Environment.NewLine, current.Issues));
        var tree = current.Tree;
        var modifiers = Enumerable.Range(0, tree.NodeCount)
            .Where(n => tree.Language!.GetKindName(tree.Kind(n)) == "FileModifier").ToArray();
        Assert.NotEmpty(modifiers);
        Assert.All(modifiers, modifier =>
        {
            var typed = FileModifierModifier.Create(tree, modifier);
            Assert.Equal("file", tree.GetText(typed.Keyword.Index).ToString());
        });
    }

    [Theory]
    [InlineData("public file class C {}")]
    [InlineData("file internal struct S {}")]
    [InlineData("file file interface I {}")]
    [InlineData("class C { file class N {} }")]
    [InlineData("interface I { file class N {} }")]
    [InlineData("file class C { file record N(int X); }")]
    [InlineData("class C { file int field; }")]
    [InlineData("class C { file void M() {} }")]
    [InlineData("interface I { file int P { get; } }")]
    [InlineData("@file class C {}")]
    [InlineData("partial file class C {}")]
    [InlineData("file partial readonly struct S {}")]
    [InlineData("f\\u0069le class C {}")]
    public void Invalid_modifier_uses_are_rejected(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.False(document.Accepted);
    }

    [Theory]
    [InlineData("struct @file {} class C { @file field; @file Get() => field; }")]
    [InlineData("class C { int file; int M(int file) => file; }")]
    [InlineData("namespace file; class @file {}")]
    [InlineData("int file = 1; System.Console.WriteLine(file); file class C {}")]
    [InlineData("int file() => 1; System.Console.WriteLine(file());")]
    [InlineData("class C { int M() { int file = 0; return file; } }")]
    [InlineData("file class fileScoped {}")]
    [InlineData("class f\\u0069le {}")]
    [InlineData("using @file = System.String; class C {}")]
    [InlineData("using f\\u0069le = System.String; class C {}")]
    [InlineData("file class L {} class C { L Value; }")]
    [InlineData("class C<@file> {}")]
    [InlineData("struct @file {} class C { ref file Get(ref @file x) => ref x; }")]
    [InlineData("file value = default; System.Console.WriteLine(value); struct @file {}")]
    public void Identifier_contexts_remain_available(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(Environment.NewLine, document.Issues));
    }

    [Theory]
    [InlineData("struct @file {} class C { file field; }")]
    [InlineData("struct @file {} class C { public file Get() => default; }")]
    [InlineData("struct @file {} interface I { file Get(); }")]
    [InlineData("struct @file<T> {} class C { file<int> field; }")]
    [InlineData("class @file { file() {} }")]
    public void Leading_unescaped_file_in_member_modifier_position_changes_in_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        using var current = Parse(source, "CSharp11");
        Assert.True(prior.Accepted, string.Join(Environment.NewLine, prior.Issues));
        Assert.False(current.Accepted);
    }

    [Theory]
    [InlineData("class file<T> {}")]
    [InlineData("struct file {}")]
    [InlineData("interface file {}")]
    [InlineData("enum file { A }")]
    [InlineData("delegate void file();")]
    [InlineData("record file;")]
    [InlineData("class C<file> {}")]
    [InlineData("delegate void D<file>();")]
    [InlineData("class C { void M<file>() {} }")]
    [InlineData("class C { void M() { void Local<file>() {} Local<int>(); } }")]
    [InlineData("using file = System.String; class C {}")]
    [InlineData("global using /*keep*/ file = System.String; class C {}")]
    public void Unescaped_file_is_a_restricted_type_or_using_alias_name_from_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.True(prior.Accepted, string.Join(Environment.NewLine, prior.Issues));
        using var current = Parse(source, "CSharp11");
        Assert.False(current.Accepted);
        var issue = Assert.Single(current.Issues, issue => issue.Code is "CSN2010" or "CSN2012");
        Assert.Equal("file", source.Substring(issue.Span.Start, issue.Span.Length));
    }

    [Fact]
    public void Adding_only_the_module_enables_file_types_in_a_custom_composition()
    {
        const string source = "file record struct Local(int X);";
        var builder = CSharp10Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        using var custom = builder.Add(FileLocalTypesModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(custom.Success && !custom.HasErrors);

        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.Contains("csharp11.file-local-types", profile.Features);
        Assert.DoesNotContain("csharp-11.0.file-local-types", profile.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "file.cs", []));
}
