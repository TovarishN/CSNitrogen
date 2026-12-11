# C# 13 params collections

C# 13 permits eligible collection types in `params` declarations. For example, `params ReadOnlySpan<int> values` can accept expanded arguments. A ref-like collection can also use `params scoped`. Collection eligibility and argument expansion depend on binding. [C# 13 params collections proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-13.0/params-collections.md)

## C# 12 compatibility decision

```csharp
using Values = int[];
class C { void M(params Values values) {} }
```

Pinned Roslyn compiles this declaration under C# 12 and C# 13. Both published CSNitrogen profiles reject it in ordinary declarations. The C# 12 lambda grammar already accepts named `params` types and relies on the compiler to resolve them.

- **Recommendation.** Add named `params` types to ordinary declarations in both C# 12 and C# 13. The C# 12 syntax parser will also accept spellings such as `params ReadOnlySpan<int> values`. Roslyn will still reject non-array collections under C# 12 with CS9202. This also handles array aliases defined outside the source file.
- **Preserve the C# 12 parser's current declaration acceptance.** Start the named-type extension in C# 13. C# 12 ordinary declarations will still reject valid array aliases, and C# 12 lambdas will retain their current syntax acceptance.

## Grammar and typed trees

Extend the existing final-parameter slot in ordinary parameter and indexer lists. Keep the existing array and nullable-array alternatives and their generated nodes. Add a typed named-type alternative for alias and collection spellings. Keep the existing unscoped lambda alternative. Add a C# 13 scoped alternative to ordinary declarations and an extension point for the scoped form in lambdas. C# 1–11 retain their current composition.

Retain the requirements that `params` be last, have no default and carry no receiver modifier. Check any new nodes in the existing declaration policies for direct syntactic restrictions. Leave resolution of aliases, collection eligibility, ref-like eligibility of named types and overload resolution to the compiler. Verify method, delegate, indexer, primary constructor, local-function and lambda owners. Include invalid modifier order, explicit scoped arrays, invalid owners, following parameters and default values in the regression matrix. Verify generated node shapes, incremental parsing, C# 11–14 profile boundaries and a custom composition before preparing a candidate for exact-digest review.

## Roslyn comparison

The probe observed CS9202 in C# 12 for ordinary and lambda declarations with a non-array collection type and successful compilation under C# 13. Scoped span declarations and lambdas also compiled under C# 13. The compiler reported CS9048 for a scoped `List<int>` parameter, CS0231 for a parameter after `params`, CS1751 for a default value, CS1104 for a `this` receiver and CS1670 for an anonymous method or operator.

The disposable Nitrogen workspace compiled both extended profiles and passed 34 profile checks. It preserved the ordinary array, nullable-array and unscoped lambda node kinds. The C# 13 prototype produced the new scoped nodes, and the C# 12 prototype rejected the scoped spellings. The probe checked successful parses for ambiguity. Production grammar generation, declaration-policy integration and the full regression suite are implementation tasks.
