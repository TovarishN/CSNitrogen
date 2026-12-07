# C# 12 primary constructors and semicolon type bodies

C# 12 adds primary constructors to ordinary classes and structs and permits a semicolon body on classes, structs, interfaces and enums. A class primary constructor can also invoke its first base type. For example, `class Derived(int x) : Base(x), I;` contains a parameter list, an invocation of `Base`, and an interface entry. [C# 12 primary constructors proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-12.0/primary-constructors.md)

## Recommended typed contract

Keep `ClassDeclarationNode` and `StructDeclarationNode` as the declaration kinds for both old and new syntax. Add an optional typed `PrimaryConstructor` field after the type-parameter list. The header exposes the existing `ParameterListNode`. A class header can also expose a typed base call with a `TypeReferenceNode`, the existing `ArgumentsNode`, and an optional separated list of the interfaces that follow the call. A base list without a call remains in the existing `Bases` field. A class declaration with a base call exposes that clause through `PrimaryConstructor.BaseCall`.

Keep the existing `Members` properties and `ParseDocument.Classes` return type. An empty semicolon body yields an empty members view. Existing braced bodies retain their authored member and brace nodes. Record parsing keeps its existing primary-constructor views and rules.

The optional primary constructor inserts a child slot in the shared class and struct rules. Older profiles leave it empty. Raw child indexes after the slot move even in CSharp1–11 and tree dumps include the empty slot. The existing named properties continue to use their declared types. Semicolon-body support is selected only by the CSharp12–14 module, together with the constructor alternatives.

Separate declaration kinds could retain the exact child layout of historical nodes. That would require a parallel typed projection or a widening of `ParseDocument.Classes` to represent classes using the new syntax. It would also require routing the existing declaration policies through both families of nodes.

## Prototype evidence

The first Nitrogen workspace prototype used a direct choice between braced and semicolon bodies. It accepted the new forms, but generated a group for the braced branch and removed the four public `Members` properties.

The revised prototype used a body guard with the member list kept in its existing typed field. Generated reflection showed that all four `Members` properties remained available. The prototype parsed all 19 legal Roslyn C# 12 cases without ambiguity, including nested and file-local classes, a generic base call with constraints, a method-targeted attribute, semicolon bodies, and unchanged record syntax. It rejected six malformed cases. Five Roslyn errors passed the grammar and require source checks or compiler binding.

The production implementation should enforce the need for `this(...)` on other instance constructors in a type with a primary constructor and reject a primary constructor on a static class. Primary-parameter capture, definite assignment of `out` parameters, duplicate parameter lists across partial declarations, and base and interface type resolution remain compiler responsibilities.

Verification should compare typed spans against the pinned Roslyn compiler, preserve class projection and member types, check invalid brace/semicolon combinations and duplicate base clauses, exercise standalone composition and incremental parsing, and verify historical profiles and their admission inventories. The body guard visits the declaration body before committing to its delimiter layout, so verification should also check for regressions on braced declarations.
