# C# 12 using type aliases

- [x] Add profile-boundary tests for type aliases and unsafe directives. Verify they fail before implementation.
- [x] Widen the shared using-directive slots and keep named directives transparent. Register the new module for CSharp12–14 and refresh generated project manifests.
- [x] Check source-local restrictions and verify typed targets, mixed directive order, historical views and standalone composition.
- [x] Compare accepted and rejected examples with Roslyn. Refresh the admission pins and run the complete suite with a disposable approval in the isolated checkout. Restore the recorded approval before publishing the candidate.
