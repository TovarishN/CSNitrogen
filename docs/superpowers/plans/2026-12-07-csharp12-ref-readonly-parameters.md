# C#12 Ref Readonly Parameters Implementation Plan

> **For agentic workers:** Follow the Superpowers executing-plans skill. Verify pinned Roslyn witnesses before refreshing historical admission inputs.

Add a CSharp12 parameter-mode module using the existing typed slots for ordinary and anonymous parameters. Support both extension receiver orders and keep the function-pointer mode in a separately selectable companion. Reuse the existing modifier on function-pointer returns, which predates CSharp12. Implement the source-local indexer, operator, receiver, async and iterator rules without changing call-site binding.

- [x] Compare declaration kinds, modifier spans, version selection, and invalid forms with pinned Roslyn.
- [x] Register the two selectable grammar modules and extend the source policies for their generated nodes.
- [x] Verify custom composition and incremental edits, regenerate profile metadata, then run all suites with a disposable historical approval.

[C#12 ref readonly parameter proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-12.0/ref-readonly-parameters.md)

## Verification

The full CSNitrogen solution passed 16,095 tests with a temporary CSharp6 approval in a disposable checkout. That record was removed after testing. The candidate CSharp6 ledger SHA-256 is `a51ef9160fcabf1620f6e58024a25613fbcdc906ee21d4d45d7cff4b743f574b`.

The pinned Roslyn cases compare declaration and function-pointer modifier spans, version selection, and source-local restrictions. The Nitrogen workspace rejected both new modes in CSharp11 and parsed both in CSharp12–14. The dependency snapshot still verifies 145 source hashes at the previously merged Nitrogen revision.
