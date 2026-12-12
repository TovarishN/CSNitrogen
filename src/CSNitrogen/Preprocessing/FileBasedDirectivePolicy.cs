using CSNitrogen.Parsing;
using Nitrogen;

namespace CSNitrogen.Preprocessing;

internal static class FileBasedDirectivePolicy
{
    internal static void Check(DirectiveRecord directive, bool fileBasedProgram, bool sawToken, bool sawIf, List<ParseIssue> issues)
    {
        if (!directive.Active)
            return;

        if (!fileBasedProgram)
            issues.Add(new("CSN1210", "This directive requires file-based app mode.", directive.Span, IssueCategory.Preprocessing));
        if (sawToken)
            issues.Add(new("CSN1211", "File-based app directives must precede source tokens.", directive.Span, IssueCategory.Preprocessing));
        if (sawIf)
            issues.Add(new("CSN1212", "File-based app directives must precede any #if directive.", directive.Span, IssueCategory.Preprocessing));
        if (directive.Kind == "!" && directive.Span.Start != 0)
            issues.Add(new("CSN1213", "A shebang must begin at the first character for shells to recognize it.",
                directive.Span, IssueCategory.Preprocessing, DiagnosticSeverity.Warning));
    }
}
