using CSNitrogen.Parsing;

namespace CSNitrogen.Tests.Syntax;

public class CSharp9DefaultConstraintTests
{
    [Theory]
    [InlineData("abstract class B { public abstract T? M<T>(); } class C : B { public override T? M<T>() where T : default => default; }")]
    [InlineData("interface I { T? M<T>(); } class C : I { T? I.M<T>() where T : default => default; }")]
    [InlineData("class C : B { protected override R? A<R>(V<R> v) where R : default => v.Visit(this); }")]
    public void Default_constraints_start_in_csharp9(string source)
    {
        using var prior = Parse(source, "CSharp8");
        Assert.False(prior.Accepted);
        foreach (var profile in new[] { "CSharp9", "CSharp15" })
        {
            using var parsed = Parse(source, profile);
            Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
            var tree = parsed.Tree;
            Assert.Contains(Enumerable.Range(0, tree.NodeCount),
                n => tree.Language!.GetKindName(tree.Kind(n)) == "DefaultConstraint" && tree.GetText(n).SequenceEqual("default"));
        }
    }

    [Theory]
    [InlineData("class C { void M<T>() where T : defaultValue { } }")]
    [InlineData("class C { void M<T>() where T : @default { } }")]
    public void Longer_names_are_type_constraints(string source)
    {
        using var parsed = Parse(source, "CSharp15");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        Assert.DoesNotContain(Enumerable.Range(0, parsed.Tree.NodeCount),
            n => parsed.Tree.Language!.GetKindName(parsed.Tree.Kind(n)) == "DefaultConstraint");
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "default-constraints.cs", []));
}
