# CSharp7 local functions with value and void returns

1. Check the C# 7.0 release boundary for generic, nested, async and unsafe local functions, including block, arrow and labeled forms.
2. Extend the existing declaration-statement point. Keep the core, unsafe, and async syntax independently selectable. Reuse parameter, generic constraint, block, and expression body rules.
3. Give each local function signature and body its own await context. Apply the existing async restrictions and guard local parameters and modifiers that have source-local rules. Verify that a synchronous local function within an async method can use await as an identifier in its signature and body, and that its name still follows the enclosing context.
4. Leave ref-returning local functions to the ref-return grammar. Verify the full corpus with a disposable exact-ledger approval and publish the candidate.
