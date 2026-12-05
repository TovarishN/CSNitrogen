using CSNitrogen.Parsing;
using CSNitrogen.Profiles;
using CSNitrogen.Syntax;

namespace CSNitrogen.Tests.Syntax;

public class CSharp10SealedRecordToStringTests
{
    [Theory]
    [InlineData("record R { public sealed override string ToString()=>\"\"; }", "ToString")]
    [InlineData("record R { public sealed override string ToString()=>\"\"; } record D : R;", "ToString")]
    [InlineData("abstract record R { public sealed override string ToString()=>\"\"; }", "ToString")]
    [InlineData("record R { public sealed override string @ToString()=>\"\"; }", "@ToString")]
    [InlineData("record R { public sealed override string ToStr\\u0069ng()=>\"\"; }", "ToStr\\u0069ng")]
    [InlineData("using Text=System.String; record R { public override sealed Text ToString()=>\"\"; }", "ToString")]
    [InlineData("class C { record R { public sealed override string ToString()=>\"\"; } }", "ToString")]
    public void Sealed_tostring_on_unsealed_records_starts_in_csharp10(string source, string name)
    {
        using var prior = Parse(source, "CSharp9");
        Assert.False(prior.Accepted);
        var issue = Assert.Single(prior.Issues, issue =>
            issue.Code == "CSN2011" && issue.Category == IssueCategory.UnavailableFeature);
        Assert.Equal(name, source.Substring(issue.Span.Start, issue.Span.Length));

        using var current = Parse(source, "CSharp10");
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
    }

    [Theory]
    [InlineData("sealed record R { public sealed override string ToString()=>\"\"; }")]
    [InlineData("record R { public override string ToString()=>\"\"; }")]
    [InlineData("record R { class C { public sealed override string ToString()=>\"\"; } }")]
    [InlineData("record B { public virtual string ToString(int x)=>\"\"; } record D : B { public sealed override string ToString(int x)=>\"\"; }")]
    [InlineData("record B { public virtual string ToString<T>()=>\"\"; } record D : B { public sealed override string ToString<T>()=>\"\"; }")]
    [InlineData("record B { public virtual string M()=>\"\"; } record D : B { public sealed override string M()=>\"\"; }")]
    [InlineData("partial record R { public sealed override string ToString()=>\"\"; } sealed partial record R;")]
    [InlineData("partial record R { public sealed override string ToString()=>\"\"; }")]
    public void Earlier_allowed_forms_and_partial_records_keep_their_trees(string source)
    {
        using var parsed = Parse(source, "CSharp9");
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
    }

    [Theory]
    [InlineData("CSharp10")]
    [InlineData("CSharp14")]
    public void The_existing_method_node_retains_the_override(string profile)
    {
        const string source = "record R { public sealed override string ToString() => \"\"; } record D : R;";
        using var parsed = Parse(source, profile);
        Assert.True(parsed.Accepted, string.Join(" | ", parsed.Issues));
        var tree = parsed.Tree;
        int n = Assert.Single(Enumerable.Range(0, tree.NodeCount), index => MethodDeclarationNode.Is(tree, index));
        var method = MethodDeclarationNode.Create(tree, n);
        Assert.Equal("ToString", tree.GetText(method.Name.Index).ToString());
        Assert.Equal("()", tree.GetText(method.Parameters.Index).ToString());
        Assert.Equal(2, Enumerable.Range(0, tree.NodeCount).Count(index => RecordDeclarationNode.Is(tree, index)));
        var language = Assert.IsType<LanguageProfile>(ProfileResolver.Resolve(profile).Profile);
        Assert.Contains("csharp10.sealed-record-tostring", language.Features);
        Assert.DoesNotContain("csharp-10.0.sealed-record-tostring", language.MissingFeatures);
    }

    private static ParseDocument Parse(string source, string profile) =>
        CSharpParser.Parse(new(source, profile, "sealed-tostring.cs", []));
}
