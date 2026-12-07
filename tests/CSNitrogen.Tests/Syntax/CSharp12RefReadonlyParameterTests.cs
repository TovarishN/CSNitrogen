using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Tests.Syntax;

public sealed class CSharp12RefReadonlyParameterTests
{
    [Fact]
    public void The_fixed_parameter_keeps_individual_modifier_tokens_and_type()
    {
        const string source = "class C { void M(scoped ref /* comment */ readonly int value) {} }";
        using var candidate = CSharpParser.Parse(Request(source));
        Assert.True(candidate.Accepted);
        var tree = candidate.Tree;
        var parameter = FixedParameterNode.Create(tree, Assert.Single(Nodes(tree, FixedParameterNode.Is)));
        var modifier = RefReadonlyParameterNode.Create(tree, parameter.Mode.Value.Index);
        Assert.True(parameter.Scope.HasValue);
        Assert.Equal("ref", tree.GetText(modifier.Ref.Index).ToString());
        Assert.Equal("readonly", tree.GetText(modifier.Readonly.Index).ToString());
        Assert.Equal("ref /* comment */ readonly", tree.GetText(modifier.Index).ToString());
        Assert.Equal("int", tree.GetText(parameter.Type.Index).ToString());
    }

    [Fact]
    public void Ordinary_and_function_pointer_parameter_modes_are_separately_selectable()
    {
        const string ordinary = "class C { void M(ref readonly int x) {} }";
        const string pointer = "unsafe class C { delegate*<ref readonly int, void> P; }";
        var builder = CSharp11Composition.CreateBuilder().Add(RefReadonlyParametersModule.Instance);
        var ordinaryLanguage = builder.Build();
        using var parsedOrdinary = ordinaryLanguage.Parse(ordinary, CSharp11Composition.Start);
        using var missingPointer = ordinaryLanguage.Parse(pointer, CSharp11Composition.Start);
        Assert.True(parsedOrdinary.Success && !parsedOrdinary.HasErrors);
        Assert.True(!missingPointer.Success || missingPointer.HasErrors);
        using var parsedPointer = builder.Add(RefReadonlyFunctionPointerParametersModule.Instance).Build()
            .Parse(pointer, CSharp11Composition.Start);
        Assert.True(parsedPointer.Success && !parsedPointer.HasErrors);
        var tree = parsedPointer.Tree;
        var parameter = FunctionPointerParameterNode.Create(tree, Assert.Single(Nodes(tree, FunctionPointerParameterNode.Is)));
        Assert.True(RefReadonlyParameterNode.Is(tree, parameter.Modifier.Value.Index));

        var later = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve("CSharp12").Profile);
        Assert.Contains("csharp12.ref-readonly-parameters", later.Features);
        Assert.Contains("csharp12.ref-readonly-function-pointer-parameters", later.Features);
        Assert.DoesNotContain("csharp-12.0.ref-readonly-parameters", later.MissingFeatures);
    }

    [Fact]
    public void Incremental_mode_change_matches_fresh_parsing()
    {
        const string before = "class C { void M(ref readonly int x) {} } class D { int P => 1; }";
        const string after = "class C { void M(in int x) {} } class D { int P => 1; }";
        using var original = CSharpParser.ParseIncremental(Request(before));
        using var changed = CSharpParser.Reparse(original, Request(after), [TextChange.Between(before, after)]);
        using var fresh = CSharpParser.ParseIncremental(Request(after));
        Assert.True(original.Accepted);
        Assert.True(changed.Accepted);
        Assert.Equal(fresh.Issues, changed.Issues);
        Assert.Equal(SyntaxDumper.Dump(fresh.Tree), SyntaxDumper.Dump(changed.Tree));
        Assert.Single(Nodes(original.Tree, RefReadonlyParameterNode.Is));
        Assert.Empty(Nodes(changed.Tree, RefReadonlyParameterNode.Is));
        Assert.True(changed.ReusedNodes > 0);
    }

    private static IEnumerable<int> Nodes(SyntaxTree tree, Func<SyntaxTree, int, bool> predicate) =>
        Enumerable.Range(0, tree.NodeCount).Where(node => predicate(tree, node));

    private static ParseRequest Request(string source) => new(source, "CSharp12", "readonly-parameters.cs", []);
}
