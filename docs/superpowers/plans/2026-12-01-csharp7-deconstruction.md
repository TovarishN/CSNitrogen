# C# 7.0 deconstruction declarations

1. Reuse tuple types and expressions. Add typed nodes for nested inferred and explicit declaration targets, including discards.
2. Select declarations in statement and for-initializer positions. Keep the existing expression and initializer trees for ordinary expressions. Reuse the target forms in deconstructing foreach.
3. Check source-local restrictions on tuple assignment targets. Retain the C# 10 boundary for mixing declarations with assignments to existing variables, and leave variable binding and discard reinterpretation to semantic analysis.
4. Verify the syntax and composition boundaries with Roslyn observations and the full solution using a disposable exact-ledger approval.
