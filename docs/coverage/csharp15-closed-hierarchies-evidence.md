# CSharp15 closed hierarchies

The [closed hierarchies feature specification](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-15.0/closed-hierarchies.md) adds the contextual `closed` modifier to class and record class declarations. The CSharp15 composition exposes it as a typed modifier on existing declaration nodes. The declaration policy enforces the supported targets, rejects duplicate occurrences and checks for explicit `abstract`, `sealed` and `static` modifiers.

.NET SDK 11.0.100 Roslyn accepts ordinary, generic, nested, partial and record class witnesses. It rejects the modifier on structs, record structs, interfaces, enums and delegates. In C# 14 mode Roslyn recognizes a closed declaration and reports CS9327 during compilation. CSNitrogen enables the modifier grammar in the CSharp15 composition.

Unescaped `closed` is unavailable as a type name, type parameter name or using alias. Roslyn accepts the spelling in namespaces, extern aliases and ordinary variable positions. Verbatim or Unicode-escaped type identifiers retain their ordinary meaning. The grammar uses a type declaration lookahead before consuming the modifier. This preserves existing member type references such as an unescaped `closed` field type referring to an escaped declaration. Roslyn 11.0.100 can instead treat the member-leading token as a modifier and diagnose that spelling. CSNitrogen checks reserved type and using-alias declaration names and leaves type-reference binding to the compiler.

Same-assembly derivation, restrictions on generic derived types, exhaustiveness, interface conversions and metadata require compiler analysis. Existing switch and pattern grammar suffice for their source forms.
