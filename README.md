# CSNitrogen

C# syntax experiments and versioned grammar foundations built with Nitrogen.

**CSharp1–6 have reviewed normalized syntax coverage. CSharp7–15 and custom profiles remain partial.** See the [CSharp6 admission scope](docs/coverage/csharp6-reviewed-admission-evidence.md). Production Nitrogen modules implement names/types, expressions, statements, attributes, declarations, namespaces, unsafe syntax additions through C# 4 and scoped C# 5 async/await, with source-preserving preprocessing and historical Unicode policies. This is a parser, not a C# semantic compiler.

## Build and test

Requires the .NET SDK 10.0.100, the .NET 10.0.0 reference pack (oracle tests), and the pinned [Nitrogen dependency](https://github.com/TovarishN/Nitrogen). For a fresh clone, obtain the recorded revision in an ignored directory:

```sh
git -c core.autocrlf=false -c core.eol=lf clone https://github.com/TovarishN/Nitrogen.git .dependencies/NitrogenSource
git -C .dependencies/NitrogenSource checkout --detach 6cd21a48ae83af5425f928b8ba6105b4b73fd817
python3 eng/prepare-dependencies.py --restore-pinned --source .dependencies/NitrogenSource
python3 eng/prepare-dependencies.py --verify
dotnet build CSNitrogen.slnx -m:1 -p:UseSharedCompilation=false -p:NuGetAudit=false
dotnet test tests/CSNitrogen.Tests -m:1 -p:UseSharedCompilation=false -p:NuGetAudit=false --blame-hang-timeout 30s
dotnet test tests/CSNitrogen.Oracle.Tests -m:1 -p:UseSharedCompilation=false -p:NuGetAudit=false
```

For an existing checkout of the exact pinned Nitrogen revision, pass its path to `--source` with `--restore-pinned`. Restoration validates all 145 source hashes and preserves the reviewed manifest bytes across checkout locations. Default preparation without `--restore-pinned` records a new authoring snapshot and requires an explicit admission-pin refresh and validation. Neither mode modifies the source checkout.

`NuGetAudit=false` makes the commands independent of the remote vulnerability-metadata endpoint; it does not disable dependency restore. The local snapshot identity and source hashes are recorded in `docs/coverage/dependencies.json`. An explicit `-p:NitrogenRoot=/path/to/buildable/snapshot` overrides the snapshot location; use an isolated copy if that path must remain unchanged.

## Nitride

`nitride.nproj` lists one [Nitride](https://github.com/TovarishN/Nitride) project per named profile under `src/CSNitrogen.Syntax/Languages`, for use with Nitride's CLI, language server and VS Code extension. `nitrogen.json` remains the source; regenerate the projects with `python3 eng/generate-nitride-projects.py` (`--check` verifies them). Extensions are `.csharp1` through `.csharp14`, `.csharp7_1`–`.csharp7_3` and `.csharp1safe`, so ordinary `.cs` files are not claimed.

CSharp11–15 raw strings and raw UTF-8 literals use counted delimiters and bounded interpolation parsing in the .NET generator. Native parsing of these profiles requires Nitride support for those grammar constructs.

Nitride requires scoped parse context support for the C# 5 `await` and async contexts, which the shared `Core.ngr` declares for every profile. `nitride parse src/CSNitrogen.Syntax/Languages/CSharp5/CSharp5.nproj file.cs` prints its syntax tree. [Nitride parse parity](eng/nitride-parity/README.md) compares raw-grammar trees with Nitrogen's generated parser.

## Owning parse API

```csharp
using CSNitrogen.Parsing;

using var document = CSharpParser.Parse(
    new ParseRequest("class Example {}", "CSharp14", "example.cs", []));
Console.WriteLine(document.Accepted);        // true for this supported input
Console.WriteLine(document.ProfileComplete); // false
Console.WriteLine(document.Classes[0].Name); // Example
```

The result owns the pooled Nitrogen tree. Borrowed nodes and typed views expire when it is disposed. Access `Root` when the parse is accepted; an error tree may not have a compilation-unit root. The generated views are syntax types; the API does not bind or type-check C# programs.

Set `FileBasedProgram = true` on a `ParseRequest` to allow leading `#!` and `#:` directives with any language profile. Their payloads are available in `ParseDocument.Directives` and SDK tooling interprets them.

Named profiles are `CSharp1` through `CSharp15`, plus `CSharp7_1`, `CSharp7_2`, and `CSharp7_3`. `CSharp7` means 7.0. CSharp2 selects the baseline plus the implemented C# 2 modules; CSharp3 and later also select the bounded C# 3 additions in `src/CSNitrogen.Syntax/nitrogen.json`; CSharp3 has a separately reviewed normalized syntax contract, while differing later names do not imply complete C#6–14 syntax coverage. CSharp4 and later additionally select independent named-argument, optional-parameter, variance and generic-follower capabilities. CSharp4 uses approved frozen Unicode4 scalar continuity and a separate pinned source/factory/policy/evidence admission guard. See the [CSharp4 admission boundary](docs/coverage/csharp4-reviewed-admission-evidence.md). CSharp5 and later additionally select independently removable async-function and await-expression modules; CSharp5 uses the approved frozen Unicode4 scalar policy. Scoped body recognition and source-local await/ref/out/query/bodyless-method restrictions are implemented, and CSharp5 has its own pinned source/factory/policy/evidence admission guard. See the [CSharp5 admission boundary](docs/coverage/csharp5-reviewed-admission-evidence.md) and the [scoped proof](docs/coverage/csharp5-scoped-proof-evidence.md). Dynamic binding, awaitability, task identity, caller-information substitution, state machines and variance safety are semantic exclusions.

`CSharp15` builds on `CSharp14` and adds union declarations, closed hierarchies, extension indexers, labeled `break` and `continue`, and collection-expression arguments such as `[with(capacity: 4), 1, 2]`. All stable C# 15 syntax inventory entries are mapped, and the profile reports partial coverage pending full source review. The separate memory safety preview is outside the numbered profile. See the [collection-expression argument observations](docs/coverage/csharp15-collection-expression-arguments-evidence.md), [labeled statement observations](docs/coverage/csharp15-labeled-loop-control-evidence.md), [extension indexer observations](docs/coverage/csharp15-extension-indexers-evidence.md), [closed hierarchy observations](docs/coverage/csharp15-closed-hierarchies-evidence.md), and [union declaration observations](docs/coverage/csharp15-union-declarations-evidence.md).

The C# 15 Roslyn comparison suite runs from its own directory with the exact .NET SDK 11.0.100 and reference pack 11.0.0. The artifacts directory keeps .NET 11 build outputs separate from the .NET 10 solution outputs. It compares the same sources under C# 14 and C# 15, with separate assertions for parser acceptance, typed source spans, and compiler diagnostics.

```sh
(cd tests/CSNitrogen.CSharp15.Oracle.Tests && dotnet test --artifacts-path ./.artifacts)
```

Pass `CSharp1Safe` in `ParseRequest.Profile` to omit the unsafe grammar from C# 1. Pointer declarations and `stackalloc` are rejected, and `sizeof(int)` is retained. Pass `CSharp3NoQueries` to omit C# 3 query expressions and retain lambda expressions. Both prebuilt variants use their base version’s lexical and preprocessing rules. `ProfileResolver.Resolve` reports the omitted syntax under `MissingFeatures` relative to the full version.

`ProfileResolver.ResolveCustom` validates feature requirements and conflicts and returns a deterministic grammar selection. The parser accepts the prebuilt profile names above. Custom resolutions describe canonical capability bundles and their policies. Use `FeatureCatalog.CoverageMappings` to see which bundles supply each inventory entry.

## Composition and capability evidence

Test-only `.ngr` probes demonstrate adding generic-call and lambda syntax by module membership, expression precedence, nested interpolation with expression nodes, and selected raw-string forms. They are deliberately separate from production grammar coverage.

The finite raw-string probe supports delimiters of lengths 3, 4, and 8. A valid delimiter of length 5 is retained as an unsupported counterexample. Arbitrary raw delimiters and full production interpolation syntax remain unresolved later-version gates. C# 1 conditional compilation is implemented. C# 2 pragma payloads are preserved as opaque implementation-defined information with a warning; compiler warning/optimization effects are not applied. C# 10 enhanced `#line` directives support source-range mapping.

See [the approved design](docs/superpowers/specs/2026-10-16-csharp-versioned-grammars-design.md), [foundation plan](docs/superpowers/plans/2026-10-16-csharp-grammar-foundation.md), [feature inventory](docs/coverage/features.json), and [evidence report](docs/coverage/foundation-evidence.md). Inventory entries imported from the official release history remain unreviewed until checked against the relevant specifications; imported entries are not coverage claims.

Named profile metadata also exposes `RequestedFeatures`, `MissingFeatures`, and `CoverageIdentity`. `MissingFeatures` lists requested syntax and policy entries whose coverage requirements are unmet. A profile's `Complete` flag also requires its reviewed source contract and agreement with its generated factory. The identity hashes the embedded inventory, dependency record, composition configuration, grammar modules, and production parser, preprocessing, and profile sources.


The parser's `Tree.Text` and `MaskedText` contain a source-preserving preprocessing buffer. Use `OriginalText` for authored slices at the same offsets. `Directives`, `InactiveSpans`, `LineMappings`, and `MapLocation(offset)` expose preprocessing observations. Mapping line/character numbers are zero-based; an absent mapped file means the original document identity. For enhanced `#line` directives, `ExactLineMappings` exposes the authored extent and offset, `MapSpanExact(span)` maps a UTF-16 source range, and `MapLocation(offset).LogicalCharacter` gives the mapped column. `Character` continues to report the physical column.

See the [C# 1 lexical/preprocessing evidence](docs/coverage/csharp1-lexical-preprocessing-evidence.md) for lexical tests and Unicode scope. See the [source grammar evidence](docs/coverage/csharp1-source-grammar-evidence.md) for the current milestone, oracle discrepancies and remaining gates.

Prototype API migration: `Root.Members` replaces `Root.Types` to represent namespaces and all type declarations. `Classes` returns global classes only. Generated views remain borrowed from the owning result.

The [attribute conformance continuation](docs/coverage/csharp1-attribute-conformance-evidence.md) records the latest C# 1 fixes and oracle classifications. The initial baseline is published at [TovarishN/CSNitrogen](https://github.com/TovarishN/CSNitrogen).

The [context conformance continuation](docs/coverage/csharp1-context-conformance-evidence.md) records catch/accessor/constructor checks, corrected conditional tree shapes, the historical reference policy and expanded corpus. Prototype generated-view change: conditional false arms use `.False.Value`.

CSharp1 selects pinned Unicode3 BMP categories, CSharp2–4 select pinned Unicode4 scalar categories, and later partial profiles retain current .NET BMP categories. Raw identifier grammar is a union and requires `CSharpSyntaxPolicy.Check(tree, version)` when bypassing the public parser. See [historical Unicode evidence](docs/coverage/csharp1-historical-unicode-evidence.md). Global attribute targets now expose a typed alternative containing their Token.

The [names/types conformance continuation](docs/coverage/csharp1-type-conformance-evidence.md) maps every NamesTypes production to direct fixtures and independent typed child/span comparisons. Compiler-deferred void and standalone array-rank oracle differences are recorded explicitly.

The [cast/expression conformance continuation](docs/coverage/csharp1-cast-conformance-evidence.md) compares recursive cast operands, operator grouping and authored spans. It adds finite malformed and safe-module observations without claiming full expression coverage.

The [array/argument continuation](docs/coverage/csharp1-array-argument-evidence.md) checks dimensions, rank order, nested initializer elements, ref/out arguments and separator spans. `CSN2005` rejects direct array-creation element targets in the standard baseline; parenthesize the creation before indexing. Roslyn acceptance of initialized direct indexing is recorded as a reference discrepancy.

The [statement/control-tree continuation](docs/coverage/csharp1-statement-conformance-evidence.md) checks nested bodies, dangling else, loop headers, switch sections and exception handlers. `CSN2006` rejects duplicate default labels per switch. Missing using-resource initializers and other semantic validity remain excluded.

The [declaration/member continuation](docs/coverage/csharp1-declaration-conformance-evidence.md) compares selected typed headers, nested member order, signatures, parameters, accessors and bodies against Roslyn. The added observations require no grammar changes; constructor-name matching, modifier compatibility and operator type/arity checks remain semantic exclusions.

The [compilation-unit/namespace continuation](docs/coverage/csharp1-compilation-unit-conformance-evidence.md) checks ordered typed roots, namespaces, using aliases, global attributes, masked-source spans and borrowed-view disposal. `CSN2012` rejects global attribute targets misplaced on source-level types; local member target applicability remains excluded.

The [unsafe-composition continuation](docs/coverage/csharp1-unsafe-conformance-evidence.md) checks pointer/fixed/stackalloc views and paired module omission. The configured safe factory differs by exactly `CSharp.Unsafe`; built-in `sizeof` and ordinary shared operators remain available. This demonstrates syntax membership, while semantic safety and runtime customization remain separate work.

The [C# 1 coverage gate](docs/coverage/csharp1-coverage-gate-evidence.md) now audits the configured grammar catalog, policy mappings, fixture links and explicit completion obligations. Run `dotnet test tests/CSNitrogen.Oracle.Tests --filter FullyQualifiedName~CSharp1CoverageGateTests`. The [historical standard crosswalk](docs/coverage/csharp1-standard-crosswalk-evidence.md) now preserves 362 independently extracted grammar-heading occurrences and their candidate owners. The [root-type/pointer review](docs/coverage/csharp1-pointer-boundary-normative-evidence.md) records an earlier 31-occurrence milestone; its historical valid-syntax scope and invalid-referent phase differences remain explicit.

The [whole pending C# 1 source review](docs/coverage/csharp1-pending-normative-review.md) closes the remaining 331 occurrences: all 362 now have scoped normative/context/span review. Historical lexical/directive and Pratt-category discrepancies are corrected, and [exact logical line mapping](docs/coverage/csharp1-line-mapping-decision.md) uses `BigInteger` with checked legacy access. The approved [canonical capability contract](docs/coverage/csharp1-feature-catalog-decision.md) maps all 40 historical syntax inventory identities to 19 canonical capabilities and required policies. `FeatureCatalog.CoverageMappings` exposes these reporting mappings; selecting an inventory-only name produces `coverage-only-feature` with the required bundle. `CSharp1` reports `Complete` and `ProfileComplete` only when source, mappings, factory and policies agree. Completeness describes syntax coverage independently of input acceptance and excludes binding/type/value semantics. CSharp7–15 and custom profiles remain partial. See [verification evidence](docs/coverage/csharp1-canonical-coverage-evidence.md).

The [C# 2 conformance closure](docs/coverage/csharp2-conformance-review.md) reviews all 409 fourth-edition Annex A occurrences and the separate fixed-buffer supplement. CSharp2 completeness requires the pinned source/crosswalk/code/factory/policy gate; capability mapping alone is insufficient. [Verification evidence](docs/coverage/csharp2-conformance-evidence.md) records the actual commands and limits. The [generated is/as operand API migration](docs/coverage/csharp2-type-operand-migration.md) is an approved compatibility change. Custom resolutions remain metadata only.

The [CSharp3 historical source and seam proof](docs/coverage/csharp3-seam-proof-evidence.md) pins the original Version 3.0 specification and exercises test-only additive lambda, query and construction grammars over the CSharp2 baseline. It records known source-policy gaps and the production continuation plan; named profiles remain unchanged.

The [CSharp3 production continuation](docs/coverage/csharp3-production-evidence.md) adds lambda/query/construction/receiver modules and historical declaration context policies. The Unicode4 contract and three generic-member corrections were approved. The [reviewed CSharp3 admission](docs/coverage/csharp3-reviewed-admission-evidence.md) closes455 source occurrences and the1175-alternative representative matrix through a separate pinned source/factory/policy/evidence gate. Named CSharp3 now reports completeness independently of document acceptance; semantic compilation remains excluded.
