# CSharp7.3 prose alignment review

Reviewed all 26 working-text blocks and 9 PDF spans in the [comparison report](csharp7-main-text-differences.json), SHA-256 `afb657153538290fcd602ee1d68784998b94d2121669953faf66072065ec3d77`. The published PDF governs the syntax contract. The comparison uses a lossy normalization and ordered search, so this review covers the listed candidates. The working-text column identifies a chapter block by its start line. The PDF column uses the report's anchor after each span.

| Working-text blocks | PDF span before | Disposition |
|---|---|---|
| `terms-and-definitions.md:48` | `general-description.md:1` | The compile-time warning definition matches apart from the last character of its final word in the PDF extraction. No parse rule follows from this definition. |
| `expressions.md:3150` | — | The working text introduces the two allowed `stackalloc` contexts with a sentence absent on PDF page 225 (file page 253). The PDF retains the numbered list and the restriction that follows it. Use the list and restriction for the syntax contract below. |
| — | `expressions.md:832`, `expressions.md:852` | Each unmatched span is one `o` from the nested list in the type-inference section. Type inference itself is outside parser coverage. |
| `expressions.md:5109`, `expressions.md:5188`, `expressions.md:5226`, `expressions.md:5268`, `expressions.md:5331`, `classes.md:1347`, `structs.md:330`, `structs.md:378` | — | These informative example output blocks contain only digits and line breaks. The PDF normalizer drops standalone numerals with the page numbers. |
| `grammar.md:11`, `grammar.md:544`, `grammar.md:546`, `grammar.md:2676`, `grammar.md:2678`, `grammar.md:2760` | `portability-issues.md:13` | The search skips the Annex A grammar blocks and their intervening headings and boundary marker. The separate [annex comparison](csharp7-pdf-differences.json) verifies all 489 rule bodies. |
| `portability-issues.md:1`, `portability-issues.md:3`, `portability-issues.md:5`, `portability-issues.md:7`, `portability-issues.md:9`, `portability-issues.md:11` | `portability-issues.md:13` | The same span ends with the introduction to the list in informative Annex B. The search resynchronizes at its first numbered item. |
| `standard-library.md:587` | `standard-library.md:589` | The PDF spells the interface name `IFormattable`. The working paragraph omits the second `t`. The difference concerns a library contract. |
| `standard-library.md:609`, `standard-library.md:798` | `standard-library.md:781`, `standard-library.md:923` | Format-specifier tables differ in repeated page headings, HTML list tags and isolated cell text. The differences concern runtime formatting. The PDF remains the reference for those cells. |
| — | `documentation-comments.md:113` | The unmatched `<code>` is part of the §D.3.3 heading. The tag and its example appear in both texts. |
| `bibliography.md:1` | `bibliography.md:3` | The working heading includes the annex letter. The extracted PDF heading consists of the bibliography title. |

## Stack allocation in CSharp7.3

Under §12.8.21, the containing expression must be a local variable initializer or the right side of a simple assignment used as an expression statement. Within the containing expression, `stackalloc` may occupy the whole expression or one of the two result operands of a conditional expression that occupies the whole expression. The positive and negative witness pairs should exercise both hosts, both conditional operands, and nested uses that the C# 8 extension later permits. §23.9 supplies the separate unsafe result rules. Type conversion, allocation size and safe context require their own scope analysis. [Published seventh edition, file page 253](https://ecma-international.org/wp-content/uploads/ECMA-334_7th_edition_december_2023.pdf#page=253)

## Grammar outside Annex A

The pinned seventh-edition index reproduces with all 489 Annex A rule bodies matching their working-text chapter definitions. Running the extractor with `--edition 7 --check --list-outside-annex` on the pinned `standard/` directory reports two additional grammar definitions. Both are in informative Annex D.2 and describe special spellings of ordinary comments.

| Rule | Working-text location | Parser evidence |
| --- | --- | --- |
| `Single_Line_Doc_Comment` | `documentation-comments.md:22` | `///` before an attributed declaration is trivia and preserves the declaration's UTF-16 offsets. |
| `Delimited_Doc_Comment` | `documentation-comments.md:26` | `/** … */` has the same behavior. |

The examples contain incomplete XML. XML validation and documentation generation belong to the documentation tool. [Published Annex D.2](https://ecma-international.org/wp-content/uploads/ECMA-334_7th_edition_december_2023.pdf#page=675) · [Parser witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73LexicalSourceReviewTests.cs)

## Lexical prose changes from the sixth edition

The comparison uses the pinned sixth and seventh working texts and checks the syntax-bearing changes below against the published seventh edition.

| Clause | Seventh-edition reading | CSNitrogen evidence |
| --- | --- | --- |
| §6.2.5 Grammar ambiguities | More followers retain a generic name. Query keywords and certain declaration contexts have separate rules. A qualified name after `is` is tried as a type first, then as a constant expression during binding. | Generic names keep their predecessor trees before `\|` and `^`. Typed out variables and declaration patterns have generic type nodes. The seventh-edition follower module preserves the generic expression name before the additional operators and an opening bracket. The type-versus-constant choice keeps the existing type-first tree for binding. |
| §6.3.2 Line terminators | Delete a terminal Control-Z before lexical processing. | The seventh profile now masks the final marker in full and incremental parsing and preserves source coordinates. [Control-Z witness](../../tests/CSNitrogen.Tests/Lexing/CSharp4LexicalSourceTests.cs) |
| §6.4.3 Identifiers | The role of `_` distinguishes discard and named-element contexts. | Dedicated discard designations are recognized in patterns, declarations and deconstruction. An ordinary bare underscore retains its identifier tree for binding. [Discard witnesses](../../tests/CSNitrogen.Tests/Syntax/CSharp7DiscardTests.cs) |
| §6.4.5 Numeric literals | Binary literals and digit separators alter token shape. Literal values and types still involve compiler checks. | Existing numeric tests cover the lexical alternatives and rejection at separator boundaries. [Numeric witnesses](../../tests/CSNitrogen.Tests/Syntax/CSharp7NumericLiteralTests.cs) |
| §6.5.8 Line directives | The upper bound for a numeric line directive is implementation-defined. | The CSharp7_3 profile maps positive values through `0xFEEFED`. From `0xFEEFEE` through the positive Int32 range it warns and leaves the previous mapping in force. Zero and values above Int32 are rejected. The PDB boundary tests agree with the corresponding Roslyn warning. |

The published `#line` filename production requires a nonempty name, and its character set excludes `#` while the adjacent comment excludes a quotation mark. CSNitrogen and Roslyn both accept `#line 10 ""` and `#line 10 "a#b.cs"`. The approved CSharp7_3 contract follows Roslyn for both spellings. [Published §6.5.8](https://ecma-international.org/wp-content/uploads/ECMA-334_7th_edition_december_2023.pdf#page=67)

### Generic-name observations

From CSharp7, the selectable generic follower module recognizes logical AND and OR, single ampersand, opening bracket, less-than, less-than-or-equal, greater-than-or-equal, and the `is` and `as` keywords. These followers use the existing typed nodes for simple names and for ordinary, base, predefined-type, and pointer members. The lookahead distinguishes an operator from a prefix of a different token, and keyword followers require identifier boundaries. This capability follows the C# 7.0 boundary recorded in Roslyn's parser. [Roslyn parser](https://raw.githubusercontent.com/dotnet/roslyn/main/src/Compilers/CSharp/Portable/Parser/LanguageParser.cs) · [Parser witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73LexicalSourceReviewTests.cs)

The approved CSharp7_3 contract follows Roslyn when a standalone `>` or a contextual query keyword follows an ambiguous expression name. The tested query keyword cases and `F<T> > x` report syntax errors. `F<T>>x` retains the shift inside a comparison; after `is`, `x is A<B>> y` keeps the generic type and an outer comparison. Ordinary `F<T> + x` retains its relational reading. [Published §6.2.5](https://ecma-international.org/wp-content/uploads/ECMA-334_7th_edition_december_2023.pdf#page=41) · [Roslyn observations](../../tests/CSNitrogen.Oracle.Tests/CSharp73LexicalSourceReviewTests.cs)

The declaration tests retain the generic type before an identifier in `is`, `case`, `out`, and typed deconstruction. Roslyn also produces a declaration-expression tree in an ordinary tuple value and reports CS8185 during compilation. The standalone tuple sample `(A<B,C> D, E)` remains a parser tree difference for that invalid declaration context. [Declaration witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73LexicalSourceReviewTests.cs)

This pass covers the source-local grammar inventory and the lexical prose changes above. Review of the remaining normative chapters is open.

## Expression and statement contexts

The first pass through chapters 12 and 13 compares the source contexts below with CSharp7_3 and Roslyn 5.0. Positive witnesses check both the CSNitrogen node kind and successful Roslyn compilation. Rejection witnesses compare CSNitrogen's source-local checks with Roslyn's compilation diagnostics. [Pinned expression chapter](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/expressions.md) · [Pinned statement chapter](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/statements.md)

| Clause | Reviewed context | Parser result |
| --- | --- | --- |
| §12.16 Throw expression | The right operand of null coalescing and either result of a conditional may throw. A direct throw expression after `return` falls outside the listed contexts. | Retains a `ThrowExpression` in the positive examples and rejects the direct return. Exception conversion belongs to binding. |
| §12.18 Conditional operator and §12.21.3 Ref assignment | Ref conditionals select between two ref operands. Ref reassignment has its own right operand and result. | Retains distinct `RefConditionalExpression` and `RefAssignmentExpression` nodes. Writability, variable identity and the safe context of the referent require further compiler analysis. |
| §13.6.1 and §13.6.4 Declarations and local functions | An expression-bodied local function is valid in a block. An unbraced `if` body cannot be a declaration. | Recognizes the block declaration as a `LocalFunctionStatement` and rejects the embedded declaration. Name collisions and capture rules belong to binding and definite-assignment analysis. |
| §13.8.3 Switch statement | A declaration pattern may have a `when` guard. | Retains a `PatternSwitchLabel`. Pattern compatibility, guard typing and case subsumption require compiler analysis. |
| §13.9.5 Foreach statement | A reference iteration may declare a readonly reference. | Retains a `ReferenceForeach` node for a `Span<int>` example. Enumerator selection and writability remain compiler checks. |
| §13.10.5 Return statement | Ref-returning declarations and ref returns must agree. | Retains the `RefReturnStatement` and rejects both tested ref/value mismatches. The source-local checks below cover two other return restrictions. |

The return policy diagnoses a return that exits a `finally` block (CSN2087, Roslyn CS0157). It stops at the nearest function, so a return inside a lambda or local function declared within that block is permitted. It also diagnoses value returns from explicitly `void` methods and local functions (CSN2088, Roslyn CS0127). A bare return and a void method's expression body retain their existing behavior.

Returning a by-value parameter by reference still parses. Roslyn reports CS8166 during ref escape analysis. [Expression and statement witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73ExpressionStatementReviewTests.cs)

This pass covers the listed contexts. The other chapter 12 and 13 contexts and the remaining normative chapters are open.

## Jump targets, rethrows and iterator placement

This pass compares the CSharp7_3 parser and Roslyn for selected statements in §13.10.2–§13.10.6, §13.11 and §13.15. [Pinned seventh-edition statement chapter](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/statements.md)

| Context | Roslyn and CSNitrogen observations |
| --- | --- |
| Break and continue | CSNitrogen checks for the nearest eligible target in the current function. It reports CSN2090 when there is no target and CSN2091 when that target lies outside an intervening `finally` block. An inner loop within the same `finally` can still be the target. |
| Goto targets | The policy checks whether `goto case` or `goto default` has an enclosing switch. It checks accessible named labels for exits from `finally` and verifies that a matching default or unguarded case exists when the case values can be compared as decimal integers. Unresolved expressions remain available to constant binding. |
| Rethrow | A bare `throw;` requires a catch in the current function. This includes filtered catches. A local function declared inside a catch requires its own catch for a bare rethrow. |
| Yield placement | Both accept a yield in a try block with a finally clause. Both reject a yield return in the finally body or in a try block with a catch. Roslyn reports CS1625 and CS1626 for those two examples. |

The observations cover the listed contexts and leave the rest of the normative prose review open. [Jump and exception witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73JumpAndExceptionReviewTests.cs)

## Lock, using and fixed statements

This pass compares the CSharp7_3 syntax tree and Roslyn compilation diagnostics for §12.9.8, §13.13, §13.14 and §23.7. [Pinned await clause](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/expressions.md#1298-await-expressions) · [Pinned statement chapter](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/statements.md#1313-the-lock-statement) · [Pinned fixed-statement section](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/unsafe-code.md#237-the-fixed-statement)

| Clause | CSharp7_3 and Roslyn observations |
| --- | --- |
| §12.9.8 and §13.13 Lock and await | Both accept a reference-type operand. Both accept `await` in the operand and in a nested async lambda declared inside the lock. Both reject `await` in the lock body of the current function. Roslyn reports CS1996. A value-type operand parses as a lock expression and Roslyn rejects it with CS0185 after type classification. |
| §13.14 Using statement | Both accept expression acquisitions and multiple initialized resource declarators. The CSharp7_3 policy reports CSN2094 for each declared resource without an initializer, matching Roslyn CS0210. CS1674 for a non-disposable resource and CS1656 for assignment to a using variable require type or symbol checks. |
| §23.7 Fixed statement | Both accept array and pinnable-pattern initializers. CSNitrogen retains a fixed-statement tree for reassignment of a fixed local or an attempt to fix an already fixed variable. Roslyn reports CS1656 and CS0213 respectively. These diagnostics require identifying the variable and its binding or storage classification. |

[Resource statement witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73ResourceStatementReviewTests.cs)

## Pattern forms and switch applicability

This pass compares the CSharp7_3 trees with Roslyn for declaration, constant, and var patterns in chapter 11. The switch witnesses exercise the connection between pattern subsumption and case guards in §13.8.3. [Pinned pattern chapter](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/patterns.md) · [Pinned switch clause](https://github.com/dotnet/csharpstandard/blob/02d1a90122ece425cff575f47f197fb396be73d4/standard/statements.md#1383-the-switch-statement)

| Clause | CSharp7_3 and Roslyn observations |
| --- | --- |
| §11.2.2 Declaration patterns | Both accept a typed designation and a typed discard. CSNitrogen retains a declaration pattern and diagnoses a nullable type spelling. Type compatibility requires binding. Roslyn reports CS8121 for an incompatible input and pattern type that CSNitrogen parses. |
| §11.2.3 Constant patterns | Both accept null and a constant arithmetic expression as pattern operands. Both reject an untyped default operand. CSNitrogen retains the expression tree for a named case operand. Roslyn checks whether the name binds to a constant and reports CS9135 when it names a parameter. |
| §11.2.4 Var patterns | CSNitrogen retains the var designation. The specification makes it applicable to every input type, including null values. Roslyn diagnoses a use of the contextual spelling when a type named var is in scope. This requires binding. |
| §11.3 and §11.4 Subsumption and exhaustiveness | A guarded broader case allows the later string case in the tested switch. Without the guard, Roslyn reports CS8120. It also checks the guard's conversion to bool. CSNitrogen accepts the switch syntax in each case. |

[Pattern prose witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73PatternProseReviewTests.cs)

## Readonly and ref structs

This pass compares the CSharp7_3 declaration trees and Roslyn diagnostics for §16.2.1–§16.2.3 and selected safe-context rules in §16.4.12. [Published declaration clauses](https://ecma-international.org/wp-content/uploads/ECMA-334_7th_edition_december_2023.pdf#page=498) · [Published safe-context clauses](https://ecma-international.org/wp-content/uploads/ECMA-334_7th_edition_december_2023.pdf#page=507)

| Clause | CSharp7_3 and Roslyn observations |
| --- | --- |
| §16.2.1 and §16.2.3 Ref struct declarations | The tested generic declaration retains its `readonly ref partial` modifiers in order. Both accept a ref-like instance field in a ref struct. Both reject an interface list on a ref struct in C# 7.3. CSNitrogen reports CSN2011 at the list. |
| §16.2.2 Readonly member declarations | Both reject a non-readonly instance field (including a fixed buffer), an automatic instance property with a setter, and an instance field-like event. CSNitrogen reports CSN2095, CSN2096, and CSN2097 at the offending names. The parser checks members of a struct declaration that explicitly carries `readonly`. A modifier on another partial declaration requires binding. |
| §16.2.2 Printed restrictions and compiler behavior | Roslyn and CSNitrogen both accept an instance property with an explicit setter body and a static field-like event. The printed wording prohibits instance setters and field-like events more broadly. |
| §16.2.3 Ref-like type use | Roslyn rejects the tested ref-like field in an ordinary struct, array element type, conversion to `object`, and generic type argument. CSNitrogen retains the source trees. These checks require resolving the type used in each context. |
| §16.4.12 Safe context | A `Span<int>` parameter can be returned. A span initialized from `stackalloc` in the same function cannot escape by return. Both examples parse and Roslyn reports CS8352 for the latter. The return surface alone does not determine the safe context. |

[Struct declaration and safe-context witnesses](../../tests/CSNitrogen.Oracle.Tests/CSharp73StructProseReviewTests.cs)
