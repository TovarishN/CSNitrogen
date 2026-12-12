using CSNitrogen.Parsing;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp14PartialMemberTests
{
    [Theory]
    [InlineData("partial class C { partial event System.Action E,F; partial event System.Action E { add {} remove {} } partial event System.Action F { add {} remove {} } }", 3)]
    [InlineData("partial interface I { partial event System.Action E; partial event System.Action E { add {} remove {} } }", 2)]
    [InlineData("partial class C { partial event System.Action E; extern partial event System.Action E; }", 2)]
    [InlineData("partial class C { partial event System.Action E; partial event System.Action E { add => M(); remove => M(); } void M(){} }", 2)]
    [InlineData("partial class C { static partial event System.Action E; static partial event System.Action E { add {} remove {} } }", 2)]
    public void Events_retain_typed_declarations_and_the_partial_modifier(string source, int count)
    {
        using var document = Parse(source);
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        var events = Nodes(document.Tree, "PartialEventModifier").ToArray();
        Assert.Equal(count, events.Length);
        Assert.All(events, node => Assert.Equal("partial", document.Tree.GetText(node).ToString()));
        using var older = Parse(source, "CSharp13");
        Assert.False(older.Accepted);
        Assert.Empty(Nodes(older.Tree, "PartialEventModifier"));
    }

    [Theory]
    [InlineData("partial class C { public partial C(int x); public partial C(int x) {} }")]
    [InlineData("partial class C { partial C(); partial C() => System.Console.WriteLine(); }")]
    [InlineData("partial class C { partial C(); extern partial C(); }")]
    [InlineData("partial class C(int x) { public partial C(); public partial C() : this(0) {} }")]
    [InlineData("partial record C(int x) { public partial C(); public partial C() : this(0) {} }")]
    [InlineData("partial record struct S(int x) { public partial S(); public partial S() : this(0) {} }")]
    [InlineData("partial struct S { public partial S(); public partial S() {} }")]
    [InlineData("partial class C { partial @C(); partial @C() {} }")]
    public void Constructors_keep_their_body_and_initializer_slots(string source)
    {
        using var document = Parse(source);
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        Assert.Equal(2, Nodes(document.Tree, "PartialConstructorModifier").Count());
        var declarations = Nodes(document.Tree, "ConstructorDeclaration")
            .Select(node => ConstructorDeclarationNode.Create(document.Tree, node)).ToArray();
        Assert.Equal(2, declarations.Length);
        Assert.Equal(";", document.Tree.GetText(declarations[0].Body.Index).ToString());
        Assert.False(declarations[0].Initializer.HasValue);
        if (source.Contains(": this(", StringComparison.Ordinal))
            Assert.True(declarations[1].Initializer.HasValue);
    }

    [Theory]
    [InlineData("@partial")]
    [InlineData("p\\u0061rtial")]
    [InlineData("partialResult")]
    public void Escaped_or_longer_identifiers_are_return_types(string spelling)
    {
        const string prefix = "class partial {} class partialResult {} partial class C { ";
        using var document = Parse(prefix + $"{spelling} F() => throw new System.Exception(); }}");
        Assert.True(document.Accepted, string.Join("\n", document.Issues));
        Assert.Single(Nodes(document.Tree, "MethodDeclaration"));
        Assert.Empty(Nodes(document.Tree, "PartialConstructorModifier"));
    }

    [Fact]
    public void Contextual_constructor_choice_depends_on_the_profile()
    {
        const string source = "class partial {} partial class C { partial F() => new partial(); }";
        using var older = Parse(source, "CSharp13");
        Assert.True(older.Accepted, string.Join("\n", older.Issues));
        Assert.Single(Nodes(older.Tree, "MethodDeclaration"));
        using var current = Parse(source);
        Assert.False(current.Accepted);
        Assert.Single(Nodes(current.Tree, "ConstructorDeclaration"));
        Assert.Single(Nodes(current.Tree, "PartialConstructorModifier"));
        Assert.Contains(current.Issues, issue => issue.Message.Contains("containing type's name", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("class C { partial C(); }", "partial containing type")]
    [InlineData("class C { partial event System.Action E; }", "partial containing type")]
    [InlineData("partial class C { static partial C(); }", "partial instance constructor")]
    [InlineData("partial class C { partial C() : base(); }", "cannot have a constructor initializer")]
    [InlineData("partial class C { extern partial C() {} }", "cannot have a body")]
    [InlineData("partial class C(int x) { partial C() {} }", "must chain to the primary constructor")]
    [InlineData("abstract partial class C { abstract partial event System.Action E; }", "cannot be abstract")]
    [InlineData("partial class C { partial event System.Action E = null; }", "cannot have an initializer")]
    [InlineData("partial class C { extern partial event System.Action E { add {} remove {} } }", "cannot have accessor bodies")]
    [InlineData("partial class C : I { partial event System.Action I.E { add {} remove {} } } interface I { event System.Action E; }", "cannot explicitly implement")]
    [InlineData("partial class C { partial event System.Action E { add {} } }", "requires both add and remove")]
    public void Source_local_restrictions_are_reported(string source, string message)
    {
        using var document = Parse(source);
        Assert.False(document.Accepted);
        Assert.Contains(document.Issues, i => i.Message.Contains(message, StringComparison.Ordinal));
    }

    [Fact]
    public void Incremental_escape_changes_a_constructor_back_to_a_method()
    {
        var request = new ParseRequest("class partial {} partial class C { partial F() => new partial(); }", "CSharp14", "test.cs", []);
        var edited = request with { Source = request.Source.Replace("partial F", "@partial F", StringComparison.Ordinal) };
        using var before = CSharpParser.ParseIncremental(request);
        using var incremental = CSharpParser.Reparse(before, edited, [TextChange.Between(request.Source, edited.Source)]);
        using var full = CSharpParser.Parse(edited);
        Assert.False(before.Accepted);
        Assert.True(incremental.Accepted, string.Join("\n", incremental.Issues));
        Assert.Equal(SyntaxDumper.Dump(full.Tree), SyntaxDumper.Dump(incremental.Tree));
        Assert.Single(Nodes(incremental.Tree, "MethodDeclaration"));
    }

    private static ParseDocument Parse(string source, string profile = "CSharp14") =>
        CSharpParser.Parse(new(source, profile, "test.cs", []));

    private static IEnumerable<int> Nodes(SyntaxTree tree, string kind) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => tree.Language!.GetKindName(tree.Kind(node)) == kind);
}
