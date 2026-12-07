# C# 12 lambda defaults and parameter arrays

Add a selectable alternative at the existing lambda-only signature extension. Use the existing explicit parameter view inside optional entries and a type reference for the final params entry so a type alias can name the array. A signature selects the new form only when it contains a default or a parameter array.

- [x] Add profile-boundary tests and run them against the unmodified parser.
- [x] Register the grammar for CSharp12–14 and refresh generated project files. Leave existing lambda and anonymous method grammar rules as authored.
- [x] Check optional parameter ordering, ref and out defaults, and the outer rank of parameter arrays. Reuse scoped and async diagnostics on the existing nested parameter nodes.
- [x] Compare declaration spans and diagnostics with Roslyn, verify standalone composition and run all four test projects with a disposable approval for the refreshed ledger.
