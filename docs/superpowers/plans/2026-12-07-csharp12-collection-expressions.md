# C#12 Collection Expressions Implementation Plan

> **For agentic workers:** Follow the Superpowers executing-plans skill. Verify the pinned Roslyn witnesses before refreshing historical admission inputs.

Add a selectable collection-expression module for CSharp12–14. A leading spread operator owns its entire operand. Parenthesized ranges and ranges with a start remain ordinary elements. The bracket list preserves nested expressions, spread operators and an optional trailing comma.

An ordinary ternary uses the existing node. A C#12-only postfix alternative retries with a scoped preference for conditional element access if the normal true arm leaves no colon. Its condition, true arm, and false arm have the same types and positions as in the existing node. Use that node only for the retry. Preserve normal identifier, index, range, lambda, cast and pattern parsing. Apply the same switch-guard, interpolation and throw rules to both kinds. The same source can use the existing conditional kind in CSharp11 and the retry kind in CSharp12. Consumers of the CSharp12 typed tree can inspect both kinds with the same arm fields. The collection module contributes the lookahead needed to defer conditional indexing to a ternary when its operand leaves a colon, even inside higher-precedence expressions.

- [x] Add pinned Roslyn cases that compare acceptance, typed nodes and authored spans. Include C#11 rejection, configurable composition, incremental changes, and ambiguous neighbors.
- [x] Add the grammar and retry context. Run focused C#12 tests and validate that the retry does not leak into independent anonymous function or interpolation bodies.
- [x] Preserve the bracket prefix of indexed members in brace initializers and the nullable suffix after `as`. Cover parenthesized collection values and conditionals after a complete nullable type.
- [x] Register the capability and regenerate Nitride project metadata.
- [x] Refresh historical input pins, verify the full solution with a disposable approval, and present the real candidate digest for review.

[C#12 collection-expression proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-12.0/collection-expressions.md)

## Verification

The full CSNitrogen solution passed 16,056 tests with a temporary CSharp6 approval in the disposable test checkout. That record was removed after testing. The candidate CSharp6 ledger SHA-256 is `04c849db25bb6449a44daa579dd380785cec069c0b877b5a2db41627aede17e0`.

The 58 pinned Roslyn cases cover typed spans, malformed syntax, profile selection, and incremental edits. Nitrogen's configured workspace rejects the sample in CSharp11 and builds typed collection, spread, and retry nodes in CSharp12–14. The dependency snapshot still verifies 145 source hashes at the previously merged Nitrogen revision.
