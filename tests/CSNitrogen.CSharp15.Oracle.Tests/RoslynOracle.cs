using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSNitrogen.CSharp15.Oracle.Tests;

internal sealed record Observation(CompilationUnitSyntax Root, IReadOnlyList<Diagnostic> SyntaxErrors,
    IReadOnlyList<Diagnostic> CompilationErrors);

internal static class RoslynOracle
{
    private static readonly Lazy<MetadataReference[]> References = new(() =>
    {
        var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var dotnetRoot = Path.GetFullPath(Path.Combine(runtimeDirectory, "../../.."));
        var pack = Path.Combine(dotnetRoot, "packs", "Microsoft.NETCore.App.Ref", "11.0.0", "ref", "net11.0");
        if (!Directory.Exists(pack))
            throw new DirectoryNotFoundException("The C# 15 oracle requires the .NET 11.0.0 reference pack at " + pack);

        return Directory.GetFiles(pack, "*.dll").Order(StringComparer.Ordinal)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToArray();
    });

    internal static Observation Observe(string source, LanguageVersion version)
    {
        var tree = CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(version, kind: SourceCodeKind.Regular));
        var compilation = CSharpCompilation.Create("CSharp15OracleInput", [tree], References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
        return new((CompilationUnitSyntax)tree.GetRoot(), Errors(tree.GetDiagnostics()), Errors(compilation.GetDiagnostics()));
    }

    private static Diagnostic[] Errors(IEnumerable<Diagnostic> diagnostics) =>
        diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();
}
