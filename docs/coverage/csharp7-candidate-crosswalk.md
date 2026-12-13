# CSharp7 annex crosswalk

The [annex crosswalk](csharp7-candidate-crosswalk.json) links the sixth- and seventh-edition rule and alternative IDs by name and normalized text. It matches 945 alternatives in unchanged bodies and 130 inside changed bodies. For unchanged bodies, each rule pair links its alternatives by ordinal. For changed bodies, the report lists every matching alternative pair explicitly. The remaining 146 seventh-edition alternatives have separate delta witnesses. An identical spelling can still acquire a different meaning when it refers to a changed rule or when the surrounding prose changes.

The sixth-edition `local_variable_declarator` and `local_variable_declarators` names disappear because §13.6.2 refactors local declarations into explicit, inferred and ref forms. The explicit declarator retains the old optional-initializer shape and the explicit declarator list retains the comma-separated repetition. Their replacement rules need their own witnesses alongside the inferred and ref forms. [Seventh-edition source contract](csharp7-source-contract.md)

Run `python3 tools/build-csharp7-candidate-crosswalk.py --check` to reproduce the crosswalk against the pinned indices.

## Seventh-edition delta witnesses

The [witness matrix](../../tests/Corpus/CSharp7/seventh-edition-delta-witnesses.json) associates 70 accepted and rejected source pairs with the 146 flagged alternative IDs. The [parser tests](../../tests/CSNitrogen.Tests/Syntax/CSharp73AnnexDeltaTests.cs) pin the crosswalk bytes, verify that each flagged ID appears once, and check acceptance, selected syntax kinds and rejection with an error under CSharp7_3. Related alternatives share an example when the same source exercises them together. For example, a decorated binary literal contains both binary digits and exercises the enclosing integer-literal alternative.

The matrix tests source syntax. A lone `var x;` can use a type named `var`, so the negative witness uses an incomplete initializer. A bare `unmanaged` constraint retains a named-type candidate for binding, so the negative witness uses a missing constraint after a comma. Ref-method modifier witnesses check spelling and declaration syntax. They leave symbol-dependent validity, such as whether an override has a matching base method, to binding. [CSharp7 source contract](csharp7-source-contract.md)

## Alternatives retained inside changed rules

The [inherited-alternative tests](../../tests/CSNitrogen.Tests/Syntax/CSharp73InheritedAlternativesTests.cs) replay the distinct CSharp6 witness for each of the 130 matches inside changed bodies under CSharp7_3. They apply the CSharp6 witness assertions to the newer profile, including fixture-specific checks for source spans, syntax kinds, or rejected contrasts. Focused examples also check that the new pattern, ref conditional, and ref assignment forms have their own syntax kinds while the neighboring `is`, `as`, value conditional, shift assignment, and ordinary argument forms retain theirs.

## Unchanged alternatives that directly reference changed rules

The inherited-alternative tests derive the direct references from the pinned seventh-edition index and the crosswalk. They skip quoted terminals and select unchanged alternatives that name a rule present in both editions whose body changed. This identifies 50 of the 945 matches in unchanged bodies. The tests replay the CSharp6 witness for each of the 50 and verify selected new child shapes inside their outer constructs. Examples include an `in` argument in a call, a pattern label in a switch section, and an `unmanaged` constraint in a constraint clause.

The other 895 matches in unchanged bodies remain outside this pass. Further review needs to consider indirect references, source-local grammar, and normative prose. CSharp7 family admission remains pending.
