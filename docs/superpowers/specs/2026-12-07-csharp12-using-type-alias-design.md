# C#12 using aliases for any type

C#12 lets a using alias name a type such as `int`, a tuple, an array, a pointer or a function pointer. It also permits `using unsafe` on aliases and `using static unsafe` for named static imports. Today `UsingDirectiveNode.Name` holds a `QualifiedNameNode`, and the containing using lists hold `UsingDirectiveNode` values. [C#12 using alias proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-12.0/using-alias-types.md)

## Recommended typed contract

Keep the existing `UsingDirectiveNode`, including `Name`, `Alias`, `NamePrefix`, `NameExtension`, and `Static`. Add a selectable C#12 module with two typed alternatives. A type alias has an alias identifier, an optional unsafe token, and a `TypeReferenceNode` target. A static-unsafe directive keeps a named target. A named alias such as `using Text = System.String;` continues to use the existing node.

An extensible `UsingDirectiveItem` rule emits the ordinary directive transparently. The C#12 module contributes the two new alternatives to that same rule. A list can hold named imports and either new directive in authored order. This changes four public property types in the shared generated API.

| Property | Current type | Proposed type |
| --- | --- | --- |
| `CompilationUnitNode.Usings` | `SyntaxList<UsingDirectiveNode>` | `SyntaxList<UsingDirectiveItemNode>` |
| `NamespaceDeclarationNode.Usings` | `SyntaxList<UsingDirectiveNode>` | `SyntaxList<UsingDirectiveItemNode>` |
| `FileScopedNamespaceDeclarationNode.Usings` | `SyntaxList<UsingDirectiveNode>` | `SyntaxList<UsingDirectiveItemNode>` |
| `GlobalUsingDirectiveNode.Directive` | `UsingDirectiveNode` | `UsingDirectiveItemNode` |

Consumers inspect the item kind before using the named, type-alias, or static-unsafe view. The signature change applies to the shared API even when using a CSharp1–11 profile. The older parser compositions select only the ordinary node and keep their existing directive trees.

The alternative is a CSharp12–14 compilation-unit and namespace view family with its own start rule. That preserves the existing shared properties, but changes the root and namespace types for the modern profiles and duplicates directive ownership and its source checks. The shared typed item keeps one grammar path for scope and ordering.

## Source and verification scope

A disposable workspace prototype passed 17 expected acceptance and kind checks in each of CSharp11 and CSharp12. It preserved named directives and recognized mixed directives at the compilation unit, in both namespace forms, and under global using wrappers. Reflection confirmed all four proposed property types and the unchanged `UsingDirectiveNode.Name` signature.

Pinned Roslyn cases establish the remaining policy checks. A bare pointer alias requires `unsafe`. The unsafe token precedes the alias identifier or follows `static`. The static target is a named type. The parser can reject top-level nullable reference spellings that are evident from syntax, including `string?` and `string[]?`. It retains `int?` and arrays whose elements are nullable references. Determining whether an arbitrary named nullable target denotes a reference type requires type binding. Existing contextual alias-name and global-using placement checks apply to the new nodes.

Production acceptance includes authored spans, typed targets, incremental edits, arbitrary interleaving, malformed directives, standalone custom composition, and the historical source inventories. The prototype establishes the typed grammar seam. Policy integration and historical verification follow the contract decision.
