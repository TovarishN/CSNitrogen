# C# 12 primary constructors implementation plan

**Goal** Add primary constructors and semicolon type bodies to CSharp12–14.

**Architecture** Keep the existing declaration views and type projections. Add shared class and struct header slots and a selectable module that enables constructor parameters, invoked base clauses, and semicolon type bodies.

**Spec** [Approved primary constructor design](../specs/2026-12-07-csharp12-primary-constructor-design.md)

- [x] Add failing profile-boundary tests for constructors and semicolon bodies.
- [x] Add the grammar module and keep named declaration fields aligned with the approved shape. Regenerate profile manifests and record the shared grammar rules in the historical inventories.
- [x] Enforce constructor chaining and static-class restrictions in declaration policy. Apply the existing direct base-type restrictions to the invoked base list.
- [x] Verify Roslyn spans, profile and composition boundaries, incremental edits, and historical projections. Compare braced parsing with the previous build.
- [x] Refresh the admission pins and run the complete suite against a disposable candidate approval. Restore the recorded approval before publishing.
