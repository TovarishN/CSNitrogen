# C# 11 raw interpolation format boundaries

The C# 11 integration uses Nitrogen's rule-local counted runs for both delimiters and calls the existing C# expression grammar for each typed hole. The same raw grammar is available in C# 11–14. Plain raw UTF-8 suffixes have their own selectable module.

## Remaining syntax contract

Roslyn treats the first top-level colon in an interpolation as the format delimiter. In `$"""{global::System.String.Empty}"""`, the expression is `global` and the format text is `:System.String.Empty`. Parenthesizing the alias-qualified expression keeps both colons inside the expression. Format text may contain a newline. A colon in an unparenthesized conditional starts format text and leaves a malformed expression.

The counted-delimiter grammar does not bound the ordinary expression call at the format delimiter. The existing expression grammar can consume a complete alias-qualified expression before the raw owner gets a chance to parse its format. The candidate reports a source-spanned unsupported-coverage diagnostic for that case and retains the raw-string inventory gap. Positive and negative cases are executable in the Roslyn oracle project.

## Candidate verification

Build this candidate with `-p:NitrogenRoot=/path/to/Nitrogen` at commit `fa4453758dcbb1ac35687f65df04948264c06d4c`. Run the typed and incremental fixtures in `CSNitrogen.Tests` and the Roslyn fixtures in `CSNitrogen.Oracle.Tests`. The current Nitride compiler cannot load the counted-run grammar.

## Recommended follow-up

Prototype a bounded syntax call in Nitrogen. A lexical owner would determine an exclusive source limit for an ordinary syntax call. The full C# expression grammar would still build the typed tree with authored positions. A C# boundary scan would find the first top-level format colon or the closing brace run while accounting for nested strings, comments and bracket nesting. Incremental tracking would account for the reads that determine the limit. The limit must also distinguish memo entries when a bounded and unbounded call can reach the same rule and source position, including in recovery.

A C#-only alternative is to carry a grammar flag that disables forms consuming colons at interpolation depth zero. That requires explicit resets at every nested bracket-owning syntax path used by an expression, and additional coverage when new modules introduce such paths.

The follow-up requires a separate Nitrogen design review. The dependency pin and historical admission record can be reviewed once the resulting CSNitrogen candidate is fixed.

[C# raw-string proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-11.0/raw-string-literal.md)
