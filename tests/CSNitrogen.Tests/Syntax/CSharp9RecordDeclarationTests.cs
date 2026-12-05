using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9RecordDeclarationTests
{
    [Theory]
    [InlineData("record R;", "R")]
    [InlineData("public sealed record R { public int Value { get; init; } };", "R")]
    [InlineData("namespace N { public partial record R(int Value); public partial record R {} }", "R")]
    [InlineData("record R<T>(T Item) where T : class;", "R")]
    [InlineData("interface I {} record Base(int Value); record R(int Value) : Base(Value), I;", "R")]
    [InlineData("interface I {} interface J {} record R : I, J;", "R")]
    [InlineData("class C { private record R(string Name = \"M\", params int[] Values); }", "R")]
    [InlineData("interface I { private record R(int Value); }", "R")]
    [InlineData("record Outer { record R; }", "R")]
    [InlineData("System.Console.WriteLine(0); record R;", "R")]
    [InlineData("System.Console.WriteLine(0); record R() {}", "R")]
    [InlineData("[System.Obsolete] record R() {}", "R")]
    [InlineData("record R([property: System.Obsolete] string Value);", "R")]
    [InlineData("partial record R { public partial int M(); public partial int M() => 1; }", "R")]
    [InlineData("struct S { record R { int P { get; } = 1; } }", "R")]
    [InlineData("interface I { record R(int Value); }", "R")]
    public void Record_declarations_start_in_csharp9(string source, string name)
    {
        using var prior = Parse(source, "CSharp8");
        Assert.DoesNotContain(Enumerable.Range(0, prior.Tree.NodeCount), n => RecordDeclarationNode.Is(prior.Tree, n));
        using var current = Parse(source, "CSharp9");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        var tree = current.Tree;
        Assert.Contains(Enumerable.Range(0, tree.NodeCount), n => RecordDeclarationNode.Is(tree, n) &&
            tree.GetText(RecordDeclarationNode.Create(tree, n).Name.Index).SequenceEqual(name));
    }

    [Theory]
    [InlineData("record R; System.Console.WriteLine(0);")]
    [InlineData("record Base(int Value); record Derived : Base(1);")]
    [InlineData("record R(ref int X);")]
    [InlineData("record R(out int X);")]
    [InlineData("record R(this int X);")]
    [InlineData("static record R;")]
    [InlineData("record class R;")]
    [InlineData("record struct R;")]
    [InlineData("abstract sealed record R;")]
    [InlineData("record R { public partial int M(); }")]
    [InlineData("namespace N { [assembly: System.Obsolete] record R; }")]
    [InlineData("public private record R;")]
    [InlineData("namespace N { private record R; }")]
    [InlineData("namespace N { new record R; }")]
    [InlineData("interface I<T> { record R<out U>; }")]
    [InlineData("unsafe record R { async System.Threading.Tasks.Task M() { await System.Threading.Tasks.Task.Delay(1); } }")]
    [InlineData("class record {} class C { record value = new record(); }")]
    [InlineData("record x = new record(); class record {}")]
    [InlineData("record Local() => new record(); class record {}")]
    [InlineData("class record {} class C { record[] Values; }")]
    public void Invalid_record_declarations_report_diagnostics(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.False(parsed.Accepted);
        Assert.NotEmpty(parsed.Issues);
    }

    [Fact]
    public void The_typed_record_preserves_positional_parameters_base_arguments_and_body()
    {
        const string source = "record R<T>(T Item) : Base(Item), I where T : class { public int Get() => 1; };";
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => RecordDeclarationNode.Is(tree, index));
        var record = RecordDeclarationNode.Create(tree, n);
        Assert.Equal("R", tree.GetText(record.Name.Index).ToString());
        Assert.Equal("<T>", tree.GetText(record.TypeParameters.Value.Index).ToString());
        Assert.Equal("(T Item)", tree.GetText(record.Parameters.Value.Index).ToString());
        Assert.Equal("Base", tree.GetText(record.Base.Value.Type.Index).ToString());
        Assert.Equal("(Item)", tree.GetText(record.Base.Value.Arguments.Value.Index).ToString());
        Assert.Equal(", I", tree.GetText(record.Base.Value.Additional.Value.Index).ToString());
        Assert.Equal("where T : class", tree.GetText(record.Constraints.Value.Index).ToString());
        Assert.Equal("{ public int Get() => 1; };", tree.GetText(record.Body.Index).ToString());
    }

    [Theory]
    [InlineData("class record {} class C { @record value = new record(); @record M() => value; }")]
    [InlineData("@record x = new record(); @record Local() => x; class record {}")]
    [InlineData("{ record value; } class record {}")]
    public void Record_can_still_be_an_identifier(string source)
    {
        using var current = Parse(source, "CSharp9");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        Assert.DoesNotContain(Enumerable.Range(0, current.Tree.NodeCount), n => RecordDeclarationNode.Is(current.Tree, n));
    }

    [Fact]
    public void Record_declarations_compose_over_an_earlier_grammar()
    {
        const string source = "namespace N { record R(int Value); }";
        var builder = CSharp8Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp8Composition.Start);
        using var current = builder.Add(RecordDeclarationsModule.Instance).Build().Parse(source, CSharp8Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        Assert.True(current.Success && !current.HasErrors);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp9").Profile);
        Assert.Contains("csharp9.record-declarations", profile.Features);
        Assert.DoesNotContain("csharp-9.0.record-declarations", profile.MissingFeatures);
        Assert.Contains("csharp-9.0.records", profile.MissingFeatures);
    }

    [Fact]
    public void A_class_inside_a_record_is_nested()
    {
        using var parsed = Parse("record Outer { class Inner {} } class TopLevel {}", "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var type = Assert.Single(parsed.Classes);
        Assert.Equal("TopLevel", parsed.Tree.GetText(type.Name.Index).ToString());
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "records.cs", []));
}
