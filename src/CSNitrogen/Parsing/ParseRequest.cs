namespace CSNitrogen.Parsing;
public sealed record ParseRequest(string Source, string Profile, string DocumentId, IReadOnlyList<string> ConditionalSymbols)
{
    /// <summary>Allows file-based app directives independently of the selected language version.</summary>
    public bool FileBasedProgram { get; init; }
}
