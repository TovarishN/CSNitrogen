using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp11RefFieldTests
{
    [Theory]
    [InlineData("ref struct S { public ref int F; }")]
    [InlineData("ref struct S { public ref int F, G; }")]
    [InlineData("ref struct S { public readonly ref int F; }")]
    [InlineData("ref struct S { public ref readonly int F; }")]
    [InlineData("readonly ref struct S { public readonly ref readonly int F; }")]
    [InlineData("ref struct S { public ref int[] F; }")]
    [InlineData("ref struct S { public ref (int, int) F; }")]
    [InlineData("ref struct S { public required ref int F; }")]
    [InlineData("ref struct S { public required ref readonly int F; }")]
    [InlineData("ref struct S { public new ref int F; }")]
    [InlineData("ref struct S { static int X; public ref int F = ref X, G; public S() {} }")]
    [InlineData("ref struct S { static int X, Y; public ref readonly int F = ref (true ? ref X : ref Y); public S() {} }")]
    [InlineData("ref struct S { public ref int F; public S(ref int p) { F = ref p; } public ref int P => ref F; }")]
    [InlineData("partial struct S { public ref int F; } ref partial struct S {}")]
    [InlineData("ref partial struct S { static int X; public ref int F = ref X; } partial struct S { public S() {} }")]
    public void Ref_fields_start_at_csharp11(string source)
    {
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("class C { public ref int F; }")]
    [InlineData("struct S { public ref int F; }")]
    [InlineData("record struct R { public ref int F; }")]
    [InlineData("interface I { ref int F; }")]
    [InlineData("ref struct S { class N { public ref int F; } }")]
    [InlineData("ref struct S { public static ref int F; }")]
    [InlineData("ref struct S { public volatile ref int F; }")]
    [InlineData("ref struct S { public extern ref int F; }")]
    [InlineData("ref struct S { protected ref int F; }")]
    [InlineData("ref struct S { public public ref int F; }")]
    [InlineData("readonly ref struct S { public ref readonly int F; }")]
    [InlineData("ref struct S { public required readonly ref int F; }")]
    [InlineData("ref struct S { public ref int F = 0; public S() {} }")]
    [InlineData("ref struct S { public ref int F = default; public S() {} }")]
    [InlineData("ref struct S { public ref int F = ref X; static int X; }")]
    [InlineData("ref struct S { public ref int F = (ref X); public S() {} static int X; }")]
    [InlineData("class C { void M() { ref int f; } }")]
    public void Invalid_ref_field_forms_are_rejected(string source)
    {
        using var document = Parse(source, "CSharp11");
        Assert.False(document.Accepted);
    }

    [Theory]
    [InlineData("new S { F = ref x }")]
    [InlineData("new() { V = 1, F = ref x, }")]
    [InlineData("new S { F = ref x, [0] = 1 }")]
    [InlineData("s with { F = ref x }")]
    [InlineData("s with { V = 1, F = ref x, }")]
    public void Ref_object_and_with_initializers_use_distinct_typed_nodes(string expression)
    {
        string source = "ref struct S { public ref int F; public int V; public int this[int i] { set {} } " +
            $"static S Make(S s, ref int x) => {expression}; }}";
        using var prior = Parse(source, "CSharp10");
        Assert.False(prior.Accepted);
        using var current = Parse(source, "CSharp11");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        var tree = current.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        bool with = expression.StartsWith("s with", StringComparison.Ordinal);
        if (with)
        {
            int initializer = Assert.Single(nodes, n => WithInitializerNode.Is(tree, n));
            var withInitializer = WithInitializerNode.Create(tree, initializer);
            Assert.False(withInitializer.Members.HasValue);
            Assert.True(withInitializer.ReferenceMembers.HasValue);
            int node = Assert.Single(nodes, n => RefWithMemberInitializerNode.Is(tree, n));
            var member = RefWithMemberInitializerNode.Create(tree, node);
            Assert.Equal("ref x", tree.GetText(member.Operand.Index).ToString());
        }
        else
        {
            int node = Assert.Single(nodes, n => RefMemberInitializerValueMemberInitializerValueExtension.Is(tree, n));
            var value = RefMemberInitializerValueMemberInitializerValueExtension.Create(tree, node);
            Assert.Equal("ref x", tree.GetText(value.Operand.Index).ToString());
        }
    }

    [Theory]
    [InlineData("F = ref x V = 1")]
    [InlineData("V = 1 F = ref x")]
    public void Ref_with_initializers_require_commas_between_members(string members)
    {
        string source = "ref struct S { public ref int F; public int V; " +
            $"static S Make(S s, ref int x) => s with {{ {members} }}; }}";
        using var document = Parse(source, "CSharp11");
        Assert.False(document.Accepted);
    }

    [Fact]
    public void The_ref_field_module_can_be_composed_independently()
    {
        const string source = "ref struct S { public ref int F; }";
        var builder = CSharp10Composition.CreateBuilder();
        using var prior = builder.Build().Parse(source, CSharp10Composition.Start);
        Assert.True(!prior.Success || prior.HasErrors);
        using var current = builder.Add(RefFieldsModule.Instance).Build().Parse(source, CSharp10Composition.Start);
        Assert.True(current.Success && !current.HasErrors);
    }

    [Fact]
    public void Ordinary_fields_ref_fields_properties_and_locals_have_distinct_nodes()
    {
        const string source = """
            ref struct S
            {
                static int Value;
                public readonly ref readonly int First = ref Value, Second;
                public S() {}
                public ref readonly int Current => ref First;
                public int Read() { ref readonly int local = ref Current; return local; }
            }
            """;
        using var document = Parse(source, "CSharp14");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        Assert.Single(nodes, n => FieldDeclarationNode.Is(tree, n));
        Assert.Single(nodes, n => ExpressionBodiedPropertyMemberDeclarationExtension.Is(tree, n));
        Assert.Single(nodes, n => ReadonlyRefLocalStatementStatement.Is(tree, n));
        int index = Assert.Single(nodes, n => RefFieldDeclarationNode.Is(tree, n));
        var field = RefFieldDeclarationNode.Create(tree, index);
        Assert.Equal("ref readonly", tree.GetText(field.Ref.Index).ToString());
        Assert.Equal("int", tree.GetText(field.Type.Index).ToString());
        Assert.Equal(2, field.Variables.Count);
        Assert.Equal("First", tree.GetText(field.Variables[0].Name.Index).ToString());
        Assert.Equal("ref Value", tree.GetText(field.Variables[0].Initializer.Value.Operand.Index).ToString());
        Assert.False(field.Variables[1].Initializer.HasValue);
        var profile = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp11").Profile);
        Assert.Contains("csharp11.ref-fields", profile.Features);
        Assert.DoesNotContain("csharp-11.0.ref-fields", profile.MissingFeatures);
    }

    [Fact]
    public void Ordinary_object_and_with_members_keep_their_typed_value_properties()
    {
        const string source = "struct S { public int F; static S M(S s) => new S { F = 1 }; static S N(S s) => s with { F = 2 }; }";
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int objectMember = Assert.Single(nodes, n => MemberInitializerNode.Is(tree, n));
        Nitrogen.SyntaxNode objectValue = MemberInitializerNode.Create(tree, objectMember).Value;
        Assert.Equal("1", tree.GetText(objectValue.Index).ToString());
        int member = Assert.Single(nodes, n => WithMemberInitializerNode.Is(tree, n));
        ExpressionNode withValue = WithMemberInitializerNode.Create(tree, member).Value;
        Assert.Equal("2", tree.GetText(withValue.Index).ToString());
        int initializer = Assert.Single(nodes, n => WithInitializerNode.Is(tree, n));
        Assert.True(WithInitializerNode.Create(tree, initializer).Members.HasValue);
    }

    [Fact]
    public void Ref_returning_lambdas_keep_the_ordinary_with_member_list()
    {
        const string source = """
            struct S
            {
                public delegate ref int Reader();
                public Reader Read;
                static int value;
                static S Make(S s) => s with { Read = ref int () => ref value };
            }
            """;
        using var document = Parse(source, "CSharp11");
        Assert.True(document.Accepted, string.Join(" | ", document.Issues));
        var tree = document.Tree;
        var nodes = Enumerable.Range(0, tree.NodeCount);
        int initializer = Assert.Single(nodes, n => WithInitializerNode.Is(tree, n));
        var withInitializer = WithInitializerNode.Create(tree, initializer);
        Assert.False(withInitializer.ReferenceMembers.HasValue);
        Assert.True(withInitializer.Members.HasValue);
        var member = withInitializer.Members.Value.Items[0];
        Assert.True(LambdaExpressionExpression.Is(tree, member.Value.Index));
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "ref-fields.cs", []));
}
