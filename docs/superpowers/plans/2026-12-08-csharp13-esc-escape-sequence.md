# C# 13 ESC escape sequence implementation plan

**Goal** Add the lowercase \e spelling to CSharp13 and CSharp14, including regular interpolated text and UTF-8 literals.

**Architecture** Add separate grammar alternatives that select the new syntax only when a literal text segment contains the actual escape. Keep ordinary literals in their existing views and retain independent composition of regular, UTF-8 and interpolated literal support.

- [x] Verify profile-boundary tests fail on the baseline.
- [x] Add the core grammar and the UTF-8 and interpolation modules. Register them in the two modern profiles and reuse the existing primary and lexical policy checks.
- [x] Verify Roslyn token values, authored spans, interpolated holes, incremental edits and standalone composition.
- [x] Verify workspace loading, refresh admission hashes and run all test projects with a disposable approval.
