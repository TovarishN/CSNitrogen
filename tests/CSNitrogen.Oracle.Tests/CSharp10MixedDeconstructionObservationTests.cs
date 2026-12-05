using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.Oracle.Tests;

public class CSharp10MixedDeconstructionObservationTests
{
    [Theory]
    [InlineData("(x,int y)=(1,2);")]
    [InlineData("(var y,x)=(1,2);")]
    [InlineData("(F,(a[0],int y))=(1,(2,3));")]
    [InlineData("((int y,F),x)=((1,2),3);")]
    [InlineData("(x,var (y,z))=(1,(2,3));")]
    [InlineData("for (G(), (x,int y)=(1,2);false;) {}")]
    [InlineData("for ((x,int y)=(1,2), G();false;) {}")]
    [InlineData("if (true) (x,int y)=(1,2);")]
    [InlineData("(R(),int y)=(1,2);")]
    [InlineData("(var(x,F)[0],int y)=(1,2);")]
    public void Mixed_deconstruction_compiles_from_csharp10(string statement)
    {
        var prior = Observe(statement, LanguageVersion.CSharp9);
        var current = Observe(statement, LanguageVersion.CSharp10);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Id == "CS8773");
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.Tree.GetRoot().DescendantNodes().OfType<AssignmentExpressionSyntax>(),
            assignment => assignment.Left is TupleExpressionSyntax &&
                assignment.Left.DescendantNodes().OfType<DeclarationExpressionSyntax>().Any());
    }

    [Theory]
    [InlineData("foreach ((x,int y) in new[]{(1,2)}) {}", "CS8186")]
    [InlineData("for (;false;(x,int y)=(1,2)) {}", "CS8185")]
    [InlineData("return (x,int y)=(1,2);", "CS8185")]
    [InlineData("((x,int y))=(1,2);", "CS8185")]
    [InlineData("(x,int y)+=(1,2);", "CS8185")]
    [InlineData("(a:x,int y)=(1,2);", "CS8187")]
    public void Roslyn_rejects_mixed_declaration_placement_and_labels(string statement, string diagnostic)
    {
        var current = Observe(statement, LanguageVersion.CSharp10);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == diagnostic);
    }

    [Fact]
    public void A_target_method_return_requires_binding()
    {
        var current = Observe("(G(),int y)=(1,2);", LanguageVersion.CSharp10);
        Assert.DoesNotContain(current.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(current.CompilationDiagnostics, d => d.Id == "CS0131");
    }

    private static Observation Observe(string statement, LanguageVersion version)
    {
        string source = $"class C {{ int F; int G()=>0; ref int R()=>ref F; int[] var(int a,int b)=>new int[5]; object M() {{ int x=0; int[] a=new int[1]; {statement} return null; }} }}";
        return Oracle.Observe(source, version);
    }
}
