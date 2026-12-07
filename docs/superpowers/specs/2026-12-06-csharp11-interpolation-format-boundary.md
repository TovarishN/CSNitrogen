# C# 11 raw interpolation format boundaries

The C# 11 integration uses Nitrogen's rule-local counted runs for both delimiters and calls the existing C# expression grammar for each typed hole. The same raw grammar is available in C# 11–14. Plain raw UTF-8 suffixes have their own selectable module.

## Syntax contract

Roslyn treats the first top-level colon in an interpolation as the format delimiter. In `$"""{global::System.String.Empty}"""`, the expression is `global` and the format text is `:System.String.Empty`. Parenthesizing the alias-qualified expression keeps both colons inside the expression. Format text may contain a newline. A colon in an unparenthesized conditional starts format text and leaves a malformed expression. [C# raw-string proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-11.0/raw-string-literal.md)

The lexical owner uses a bounded group for its expression and optional alignment. Its boundary finder stops at the first top-level colon or closing brace. It uses the same iterative scanner as directive preprocessing to distinguish code from nested strings and comments. The grammar still validates the expression, brace width and format tail. Scanner reads participate in incremental invalidation, and Nitrogen keeps memo entries for the bounded call inside its input slice. [Counted delimiters](https://github.com/TovarishN/Nitrogen/pull/95) · [Bounded syntax](https://github.com/TovarishN/Nitrogen/pull/96)

## Verification

The default dependency snapshot uses merged Nitrogen commit `6cd21a48ae83af5425f928b8ba6105b4b73fd817`. The typed C# and pinned Roslyn tests cover counted delimiters, alias-shaped format text, alignment, nested literals, comments, incremental edits and recovery before a following directive. The nesting regression covers 132 regular interpolations inside a raw hole.

The full CSNitrogen solution passed 15,994 tests with a temporary CSharp6 approval record in a disposable checkout. That record was removed after testing. The candidate CSharp6 ledger SHA-256 is `337e34d222417010f0aff98a3f69fccdddeab6929e61c22252fb3617857eea65`.

The generated .NET compositions use the authored C# helper. Native lowering for the counted and bounded grammar constructs is a separate milestone. String construction, binding and lowering remain compiler concerns.
