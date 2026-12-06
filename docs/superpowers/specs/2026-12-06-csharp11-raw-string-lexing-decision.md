# C# 11 raw-string lexing decision

C# 11 raw strings have an unbounded quote delimiter. Interpolated raw strings also use the number of opening dollar signs to determine the brace width of each hole. Both widths are determined by the source at the opening delimiter. The grammar must keep them through text and typed interpolation expressions, including a nested raw string with independent widths. [C# proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-11.0/raw-string-literal.md)

## Evidence

A disposable probe exercised quote widths 3, 4, 5, 8, 17, 64, and 257. It used single-line and CRLF multiline strings with shorter quotes in the content. Interpolated cases crossed those quote widths with dollar widths 1, 2, 4, 9, and 65 and used an addition inside each hole.

| Check | Result |
| --- | --- |
| Pinned Roslyn 5.0.0 | All 49 examples were syntactically valid in C# 11. |
| Current CSNitrogen C# 11 profile | Rejected all 49 examples. |
| Source mapping into a disposable Nitrogen grammar | Preserved authored spans in 14 plain strings and 35 interpolated strings. Each hole contained a typed addition and retained its original brace spans. Nitrogen rejected 35 deliberately damaged hole expressions. A same-width text edit returned the new authored text during incremental parsing. Roslyn provided boundaries for this experiment. |
| Handwritten Nitrogen expression extension | Parsed the same 49 examples on the original source through the generated C# 11 compilation-unit rule. Its interpolation holes contained all 35 generated C# addition nodes. Incremental parsing rejected a changed closing quote width. This was a direct grammar invocation that bypassed C# directive preprocessing. |

The pinned Nitrogen token emitter returns an end position or failure and carries no captured value into a later rule. Lexical rules cannot call syntax rules. Grammar functions expand during compilation, and scoped parse contexts carry Boolean flags. The older finite probe remains valuable as a witness for quote widths 3, 4, and 8. The review found no complete declarative construction for carrying both widths through repeated typed holes. [Existing probe](../../../tests/CSNitrogen.Tests/Grammars/LexicalProbe.ngr) · [Nitrogen token emitter](https://github.com/TovarishN/Nitrogen/blob/b3494870dfb5f187bae9065227d4ef7f742aa048/Nitrogen.Grammar/TokenCodeWriter.cs) · [Nitrogen grammar context](https://github.com/TovarishN/Nitrogen/blob/b3494870dfb5f187bae9065227d4ef7f742aa048/Nitrogen.Grammar/GrammarModel.cs)

## Recommended direction

Authorize a separately reviewed Nitrogen design and disposable prototype for source-dependent delimiter widths. The design should let grammar rules measure an opening run, retain the two widths for the lifetime of one literal, and match later runs against those values. Generated raw-string nodes should reuse the C# expression grammar for interpolation values and alignment. The acceptance contract includes rollback and independent nested literals. Memoization, recovery and incremental reuse must account for the captured widths and the source read to derive them.

This gives generated compositions and tooling a shared grammar contract. The design should identify how Nitride would consume it. This decision covers design and prototype work in the sibling Nitrogen repository. A public API or production dependency update requires review of the concrete result.

## CSNitrogen-only option

Register a handwritten expression extension through the existing Nitrogen runtime. The callback holds both widths in locals, scans on the original buffer, emits authored spans and invokes the generated interpolation rule in the same parser state. Production work would cover C# 11–14 parser entry points, typed views and lexical tracking. Generated composition consumers would register the handwritten module explicitly. Nitride would require a compatible implementation or registration mechanism.

## Acceptance

- Prove arbitrary quote and brace widths, mixed shorter runs, nested raw strings, multiple expression holes, alignment and format text.
- Check indentation, whitespace-only lines, mixed line endings, adjacency and the raw UTF-8 suffix. Compare accepted and rejected cases against pinned Roslyn.
- Preserve authored UTF-16 spans and typed expression children. Verify parser recovery, incremental delimiter and text edits, and equivalent fresh parses.
- Treat directive-looking text inside raw literals as content, preserve normal directives after a literal and respect disabled regions. Verify the historical admission suites after integration.

Production raw strings and raw UTF-8 literals remain open pending this decision.
