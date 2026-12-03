using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp8InterfaceMemberObservationTests
{
    [Theory]
    [InlineData("interface I { int M() => 0; }")]
    [InlineData("interface I { public int P { set; } }")]
    [InlineData("interface I { int P { get => 0; private set {} } }")]
    [InlineData("interface I { static int P { get; set; } = 3; static int x = 1; }")]
    [InlineData("interface I { static I() {} static int operator +(I a, I b) => 1; }")]
    [InlineData("interface I { event System.Action E { add {} remove {} } }")]
    [InlineData("interface I { class C {} struct S {} interface J {} enum E { A } delegate void D(); }")]
    [InlineData("interface B { void M() {} } interface D : B { void B.M() {} }")]
    [InlineData("interface B { void M() {} } interface D : B { abstract void B.M(); }")]
    [InlineData("partial interface I { partial void M(); static partial void N(); }")]
    public void Default_interface_member_forms_compile_from_csharp8(string source)
    {
        var before = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.Contains(before.CompilationDiagnostics, d => d.Id is "CS8370" or "CS8703");
        var current = Oracle.Observe(source, LanguageVersion.CSharp8);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("interface I { int x; }", "CS0525")]
    [InlineData("interface I { I() {} }", "CS0526")]
    [InlineData("interface I { static int this[int i] => i; }", "CS0106")]
    [InlineData("interface I { abstract void M() {} }", "CS0500")]
    [InlineData("interface I { private void M(); }", "CS0501")]
    [InlineData("interface I { int P { get => 0; set; } }", "CS0525")]
    [InlineData("interface I { event System.Action E = delegate {}; }", "CS0068")]
    [InlineData("interface I { static bool operator ==(I a, I b) => true; }", "CS0567")]
    [InlineData("interface I { static int operator +() => 0; }", "CS1534")]
    [InlineData("interface I<out T> { interface J { class C {} } }", "CS8427")]
    [InlineData("interface B { void M() {} } interface D : B { public void B.M() {} }", "CS0106")]
    [InlineData("interface I { static extern I() {} }", "CS0179")]
    [InlineData("interface I { static virtual I() {} }", "CS0106")]
    [InlineData("interface I { static const int C = 0; }", "CS0504")]
    [InlineData("interface I { int P { get; private set; } }", "CS0442")]
    [InlineData("interface I { sealed virtual void M() {} }", "CS0238")]
    [InlineData("interface I { static abstract void M(); }", "CS8703")]
    public void Source_local_restrictions_have_compiler_witnesses(string source, string diagnostic)
    {
        Assert.Contains(Oracle.Observe(source, LanguageVersion.CSharp8).CompilationDiagnostics, d => d.Id == diagnostic);
    }
}
