namespace CSNitrogen.Preprocessing;
public sealed record PreprocessRequest(string Source, Version Version, IReadOnlyList<string> ConditionalSymbols)
{
    /// <summary>Allows file-based app directives independently of the selected language version.</summary>
    public bool FileBasedProgram { get; init; }
}
