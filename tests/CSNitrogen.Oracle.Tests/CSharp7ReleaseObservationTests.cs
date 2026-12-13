using CSNitrogen.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CSNitrogen.Oracle.Tests;

public class CSharp7ReleaseObservationTests
{
    private static readonly LanguageVersion[] Versions =
    [
        LanguageVersion.CSharp6,
        LanguageVersion.CSharp7,
        LanguageVersion.CSharp7_1,
        LanguageVersion.CSharp7_2,
        LanguageVersion.CSharp7_3,
        LanguageVersion.CSharp8,
    ];

    [Theory]
    [InlineData("typed default", LanguageVersion.CSharp6, "class C { int M() => default(int); }")]
    [InlineData("binary literal", LanguageVersion.CSharp7, "class C { int X = 0b1010; }")]
    [InlineData("digit separators", LanguageVersion.CSharp7, "class C { int X = 1_000; double Y = 1_000.0_5; }")]
    [InlineData("out variable", LanguageVersion.CSharp7, "class C { bool M() => int.TryParse(\"1\", out var x) && x > 0; }")]
    [InlineData("out discard in field initializer", LanguageVersion.CSharp7, "class C { bool X = int.TryParse(\"1\", out var _); }")]
    [InlineData("out variable in join source", LanguageVersion.CSharp7, "using System.Linq; class C { object M()=>from i in new[]{1} join j in new[]{int.TryParse(\"1\", out var x)?x:0} on i equals j select j; }")]
    [InlineData("guarded type pattern", LanguageVersion.CSharp7, "class C { int M(object o) { switch (o) { case int x when x > 0: return x; default: return 0; } } }")]
    [InlineData("constant shift pattern", LanguageVersion.CSharp7, "class C { const int K=1; bool M(object o)=>o is K<<2; }")]
    [InlineData("guarded constant pattern", LanguageVersion.CSharp7, "class C { int M(object o){switch(o){case 1 when o!=null:return 1;default:return 0;}} }")]
    [InlineData("discard declaration pattern", LanguageVersion.CSharp7, "class C { bool M(object o)=>o is int _; }")]
    [InlineData("unbound discard assignment", LanguageVersion.CSharp7, "class C { void M(){_=1;} }")]
    [InlineData("bound underscore assignment", LanguageVersion.CSharp6, "class C { int M(){int _=0;_=1;return _;} }")]
    [InlineData("tuple and deconstruction", LanguageVersion.CSharp7, "class C { int M() { var (x, _) = (1, 2); return x; } }")]
    [InlineData("nested explicit deconstruction", LanguageVersion.CSharp7, "class C { void M(){(int x,var (y,z))=(1,(2,3));} }")]
    [InlineData("deconstruction without tuple syntax on the right", LanguageVersion.CSharp7, "class C { class P{public void Deconstruct(out int a,out int b){a=0;b=0;}} P Pair(){return new P();} void M(){var(a,b)=Pair();} }")]
    [InlineData("deconstructing for initializer", LanguageVersion.CSharp7, "class C { void F(){} void M(){for(F(),var (x,y)=(1,2);x<2;x++){} } }")]
    [InlineData("deconstructing foreach", LanguageVersion.CSharp7, "class C { void M(){foreach((_,int x) in new[]{(1,2)}){} } }")]
    [InlineData("named tuple type and literal", LanguageVersion.CSharp7, "class C { (int left,string right) M()=>(left:1,right:\"r\"); }")]
    [InlineData("nullable tuple cast", LanguageVersion.CSharp7, "class C { object M(object x)=>((int,string)?)x; }")]
    [InlineData("array of tuples", LanguageVersion.CSharp7, "class C { object M()=>new (int,string)[1]; }")]
    [InlineData("tuple array type after is", LanguageVersion.CSharp7, "class C { bool M(object x)=>x is (int,int)[]; }")]
    [InlineData("local function", LanguageVersion.CSharp7, "class C { int M() { int Twice(int x) => x * 2; return Twice(1); } }")]
    [InlineData("synchronous local await identifier", LanguageVersion.CSharp7, "using System.Threading.Tasks; class C { async Task<int> M() { int L() { int await = 1; return await; } return L() + await Task.FromResult(1); } }")]
    [InlineData("async local function", LanguageVersion.CSharp7, "using System.Threading.Tasks; class C { int M() { async Task<int> L() => await Task.FromResult(1); return 0; } }")]
    [InlineData("ref local and return", LanguageVersion.CSharp7, "class C { int f; ref int M() { ref int x = ref f; return ref x; } }")]
    [InlineData("ref local function and property", LanguageVersion.CSharp7, "class C { int f; ref int P=>ref f; int M(){ref int L()=>ref P;return L();} }")]
    [InlineData("ref lambda", LanguageVersion.CSharp7, "class C { int f; delegate ref int D(); D M()=>()=>ref f; }")]
    [InlineData("expression-bodied constructor and accessors", LanguageVersion.CSharp7, "class C { int f; C() => f = 1; int P { get => f; set => f = value; } }")]
    [InlineData("throw expression", LanguageVersion.CSharp7, "class C { object M(object o) => o ?? throw new System.Exception(); }")]
    [InlineData("default literal", LanguageVersion.CSharp7_1, "class C { int M() => default; }")]
    [InlineData("inferred tuple name", LanguageVersion.CSharp7_1, "class C { int M() { int name = 1; var t = (name, 2); return t.name; } }")]
    [InlineData("pattern on a type parameter", LanguageVersion.CSharp7_1, "class C { bool M<T>(T value) => value is int i && i > 0; }")]
    [InlineData("in parameter and readonly ref return", LanguageVersion.CSharp7_2, "class C { int f; ref readonly int M(in int x) => ref f; }")]
    [InlineData("optional input parameter", LanguageVersion.CSharp7_2, "class C { int x; void P(in int n=1){} void M(){P();P(in x);} }")]
    [InlineData("by-reference extension receiver orders", LanguageVersion.CSharp7_2, "static class C { public static void P(this ref int x){} public static void Q(in this int x){} }")]
    [InlineData("in indexer argument", LanguageVersion.CSharp7_2, "class C { int this[in int x]=>x; int M(int i)=>this[in i]; }")]
    [InlineData("ref readonly local", LanguageVersion.CSharp7_2, "class C { int x; ref readonly int M(){ref readonly int y=ref x;return ref y;} }")]
    [InlineData("ref struct", LanguageVersion.CSharp7_2, "ref struct X { }")]
    [InlineData("readonly struct", LanguageVersion.CSharp7_2, "readonly struct X { readonly int n; }")]
    [InlineData("readonly ref partial struct", LanguageVersion.CSharp7_2, "public readonly ref partial struct X<T> where T : struct { }")]
    [InlineData("readonly ref struct", LanguageVersion.CSharp7_2, "readonly ref struct X { }")]
    [InlineData("ref conditional", LanguageVersion.CSharp7_2, "class C { int x, y; ref int M(bool b) => ref (b ? ref x : ref y); }")]
    [InlineData("ref conditional after a type test", LanguageVersion.CSharp7_2, "class C { int x,y; int M(object o)=>o is int?ref x:ref y; }")]
    [InlineData("ref conditional assignment", LanguageVersion.CSharp7_2, "class C { int x,y; void M(bool b){(b?ref x:ref y)=1;} }")]
    [InlineData("nested ref conditional", LanguageVersion.CSharp7_2, "class C { int x,y,z; int M(bool a,bool b)=>a?ref x:ref b?ref y:ref z; }")]
    [InlineData("private protected", LanguageVersion.CSharp7_2, "class C { private protected int x; }")]
    [InlineData("non-trailing named attribute constructor argument", LanguageVersion.CSharp7_2, "[A(x:1,2)] class C {} class AAttribute : System.Attribute { public AAttribute(int x, int y) {} }")]
    [InlineData("non-trailing named argument", LanguageVersion.CSharp7_2, "class C { void M(int a, int b) {} void N() => M(a: 0, 1); }")]
    [InlineData("non-trailing named index", LanguageVersion.CSharp7_2, "class C { public int this[int a, int b] => 1; int M() => this[a: 1, 2]; }")]
    [InlineData("non-trailing named base index", LanguageVersion.CSharp7_2, "class B { public int this[int a, int b] => 1; } class C : B { int M() => base[a: 1, 2]; }")]
    [InlineData("non-trailing conditional index", LanguageVersion.CSharp7_2, "class C { public int this[int a, int b] => 1; int? M() => this?[a: 1, 2]; }")]
    [InlineData("non-trailing index initializer", LanguageVersion.CSharp7_2, "class C { public int this[int a, int b] { set {} } C M() => new C { [a: 1, 2] = 3 }; }")]
    [InlineData("leading separators", LanguageVersion.CSharp7_2, "class C { int X = 0x_FF; int Y = 0b_01; }")]
    [InlineData("stackalloc local to Span", LanguageVersion.CSharp7_2, "class C { void M() { System.Span<int> s = stackalloc int[1]; } }")]
    [InlineData("stackalloc conditional local", LanguageVersion.CSharp7_2, "class C { void M(bool b) { System.Span<int> s = b ? stackalloc int[1] : stackalloc int[2]; } }")]
    [InlineData("stackalloc array initializer", LanguageVersion.CSharp7_3, "class C { void M() { System.Span<int> s = stackalloc[] { 1, 2 }; } }")]
    [InlineData("ref reassignment", LanguageVersion.CSharp7_3, "class C { void M() { int x = 0, y = 1; ref int r = ref x; r = ref y; } }")]
    [InlineData("chained ref reassignment", LanguageVersion.CSharp7_3, "class C { int x,y; void M(){ref int r=ref x;ref int s=ref x;r=ref s=ref y;} }")]
    [InlineData("readonly ref reassignment", LanguageVersion.CSharp7_3, "class C { int x,y; void M(){ref readonly int r=ref x;r=ref y;} }")]
    [InlineData("readonly ref local in for initializer", LanguageVersion.CSharp7_3, "class C { int x,y; void M(){for(ref readonly int r=ref x;r<1;r=ref y){break;}} }")]
    [InlineData("ref local in for initializer", LanguageVersion.CSharp7_3, "class C { int f; void M(){for(ref int x=ref f;;){x=1;break;}} }")]
    [InlineData("unmanaged constraint", LanguageVersion.CSharp7_3, "class C<T> where T : unmanaged { }")]
    [InlineData("enum constraint through an alias", LanguageVersion.CSharp7_3, "using E=System.Enum; class C<T> where T:struct,E {}")]
    [InlineData("delegate constraints", LanguageVersion.CSharp7_3, "class C<T,U> where T:global::System.Delegate where U:System.MulticastDelegate {}")]
    [InlineData("unmanaged resolved to a named constraint", LanguageVersion.CSharp6, "interface I{} interface unmanaged{} class C<T> where T:I, unmanaged {}")]
    [InlineData("unmanaged resolved before a constructor constraint", LanguageVersion.CSharp6, "class unmanaged{} class C<T> where T:unmanaged,new() {}")]
    [InlineData("unmanaged resolved to an alias", LanguageVersion.CSharp6, "using unmanaged=N.I; namespace N{public interface I{}} class C<T> where T:unmanaged,new() {}")]
    [InlineData("source-defined Enum name", LanguageVersion.CSharp6, "namespace System { public class Enum {} } class C<T> where T:global::System.Enum {}")]
    [InlineData("tuple equality", LanguageVersion.CSharp7_3, "class C { bool M() => (1, 2) == (1, 2); }")]
    [InlineData("out variable in field initializer", LanguageVersion.CSharp7_3, "class C { bool X = int.TryParse(\"1\", out var n) && n > 0; }")]
    [InlineData("out variable in property initializer", LanguageVersion.CSharp7_3, "class C { bool P{get;}=int.TryParse(\"1\",out var x); }")]
    [InlineData("out variable in query projection", LanguageVersion.CSharp7_3, "using System.Linq; class C { object M()=>from i in new[]{1} select int.TryParse(\"1\", out var x)?x:0; }")]
    [InlineData("stackalloc in an argument", LanguageVersion.CSharp8, "class C { static void N(System.Span<int> s) {} static void M() => N(stackalloc int[1]); }")]
    public void Observe_first_version_without_compilation_errors(string feature, LanguageVersion first, string source)
    {
        foreach (var version in Versions)
        {
            var errors = Oracle.Observe(source, version).CompilationDiagnostics
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
            bool expected = version >= first;
            Assert.True(expected == (errors.Length == 0),
                $"{feature} under {version}, expected compilation success: {expected}. Diagnostics: {string.Join<Diagnostic>(" | ", errors)}");
        }
    }

    [Fact]
    public void Trailing_digit_separator_is_invalid_across_the_boundary()
    {
        foreach (var version in Versions)
            Assert.Contains(Oracle.Observe("class C { int X = 123_; }", version).CompilationDiagnostics,
                diagnostic => diagnostic.Id == "CS1013");
    }

    [Fact]
    public void Unmanaged_and_constructor_compatibility_depends_on_name_binding()
    {
        const string declaration = "class C<T> where T:unmanaged,new() {}";
        var fallback = Oracle.Observe(declaration, LanguageVersion.CSharp7_3);
        Assert.Contains(fallback.CompilationDiagnostics, diagnostic => diagnostic.Id == "CS8375");
        var named = Oracle.Observe("class unmanaged{} " + declaration, LanguageVersion.CSharp7_3);
        Assert.DoesNotContain(named.CompilationDiagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Bare_out_underscore_uses_a_bound_name_and_typed_discard_ignores_it()
    {
        const string preamble = "class C { void F(out int n){n=1;} void M(string _){";
        var bound = Oracle.Observe(preamble + "F(out _);} }", LanguageVersion.CSharp7);
        Assert.Contains(bound.CompilationDiagnostics, diagnostic => diagnostic.Id == "CS1503");
        var discard = Oracle.Observe(preamble + "F(out int _);} }", LanguageVersion.CSharp7);
        Assert.DoesNotContain(discard.CompilationDiagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Observe_tuple_cast_and_construction_errors()
    {
        var cast = Oracle.Observe("class C { object M(int x)=>((int,int))-x; }", LanguageVersion.CSharp7);
        Assert.Contains(cast.SyntaxDiagnostics, diagnostic => diagnostic.Id == "CS1525");
        var construction = Oracle.Observe("class C { object M()=>new (int,int)(1,2); }", LanguageVersion.CSharp7);
        Assert.Contains(construction.CompilationDiagnostics, diagnostic => diagnostic.Id == "CS8181");
    }

    [Fact]
    public void Observe_bare_tuple_is_and_base_list_errors()
    {
        var typeTest = Oracle.Observe("class C { bool M(object x)=>x is (int,int); }", LanguageVersion.CSharp7);
        Assert.Contains(typeTest.CompilationDiagnostics, diagnostic => diagnostic.Id == "CS8107");
        var baseList = Oracle.Observe("class C : (int,int) {}", LanguageVersion.CSharp7);
        Assert.Contains(baseList.CompilationDiagnostics, diagnostic => diagnostic.Id == "CS1521");
    }

    [Theory]
    [InlineData("unsafe class C { static int x; public ref int GetPinnableReference()=>ref x; static void M(C c){fixed(int* p=c){}} }", "CS8320")]
    [InlineData("unsafe struct S { public fixed int Buffer[4]; } unsafe class C { static S s; static int M()=>s.Buffer[0]; }", "CS8320")]
    [InlineData("class C { static int F(string s)=>1; int F(object o)=>2; int M()=>this.F(\"\"); }", "CS0176")]
    [InlineData("class C { bool M((int,int) x,(int,int) y)=>x!=y; }", "CS8320")]
    public void CSharp73_binding_changes_use_already_admitted_syntax(string source, string priorDiagnostic)
    {
        using var prior = CSharpParser.Parse(new(source, "CSharp7_2", "release.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp7_3", "release.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));

        var priorReference = Oracle.Observe(source, LanguageVersion.CSharp7_2);
        Assert.DoesNotContain(priorReference.SyntaxDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(priorReference.CompilationDiagnostics, d => d.Id == priorDiagnostic && d.Severity == DiagnosticSeverity.Error);
        var currentReference = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.DoesNotContain(currentReference.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Ref_struct_interface_implementation_begins_in_csharp13()
    {
        const string source = "interface I {} ref struct R : I {} struct S : I {}";
        var prior = Oracle.Observe(source, LanguageVersion.CSharp12);
        Assert.Contains(prior.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var current = Oracle.Observe(source, LanguageVersion.CSharp13);
        Assert.DoesNotContain(current.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void Backing_field_attribute_target_stops_warning_in_csharp73()
    {
        const string source = "class C { [field: System.NonSerialized] int P { get; set; } }";
        using var prior = CSharpParser.Parse(new(source, "CSharp7_2", "release.cs", []));
        using var current = CSharpParser.Parse(new(source, "CSharp7_3", "release.cs", []));
        Assert.True(prior.Accepted, string.Join(" | ", prior.Issues));
        Assert.True(current.Accepted, string.Join(" | ", current.Issues));
        foreach (var version in Versions)
        {
            var diagnostics = Oracle.Observe(source, version).CompilationDiagnostics;
            Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            Assert.Equal(version < LanguageVersion.CSharp7_3,
                diagnostics.Any(diagnostic => diagnostic.Id == "CS8371" && diagnostic.Severity == DiagnosticSeverity.Warning));
        }
    }

    [Fact]
    public void Stackalloc_annex_and_compiler_disagree_on_empty_and_inferred_sized_initializers()
    {
        const string prefix = "class C { void M() { System.Span<int> s = ";
        const string suffix = "; } }";
        var empty = Oracle.Observe(prefix + "stackalloc int[] {}" + suffix, LanguageVersion.CSharp7_3);
        Assert.DoesNotContain(empty.CompilationDiagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var inferredSized = Oracle.Observe(prefix + "stackalloc[2] {1, 2}" + suffix, LanguageVersion.CSharp7_3);
        Assert.Contains(inferredSized.CompilationDiagnostics, d => d.Id == "CS8381");
    }

    [Theory]
    [InlineData("stackalloc int[1]")]
    [InlineData("b ? stackalloc int[1] : stackalloc int[2]")]
    public void Stackalloc_assignment_reports_escape_diagnostic_after_parsing(string value)
    {
        string source = $"class C {{ void M(bool b) {{ System.Span<int> s = default; s = {value}; }} }}";
        var observation = Oracle.Observe(source, LanguageVersion.CSharp7_3);
        Assert.DoesNotContain(observation.SyntaxDiagnostics, diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Contains(observation.CompilationDiagnostics, diagnostic => diagnostic.Id == "CS8353");
    }
}
