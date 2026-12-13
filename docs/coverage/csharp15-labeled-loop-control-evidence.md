# CSharp15 labeled break and continue

The CSharp15 composition adds `CSharp.LabeledLoopControl`. It extends embedded statements with dedicated nodes for `break label;` and `continue label;`. Each node exposes the existing C# identifier token, including escaped or verbatim source spelling. Ordinary jumps retain their existing syntax nodes.

The [feature specification](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-15.0/labeled-break-continue) defines an identifier operand and constrains which enclosing statement the jump can target. The syntax module consumes one identifier followed by a semicolon. Label resolution and restrictions on target kinds, function boundaries and transfers out of `finally` require binding and control-flow analysis.

With .NET SDK 11.0.100, Roslyn parsed the labeled jump in C# 14 mode and emitted CS9327 during compilation. In C# 15 mode it accepted nested loop jumps, a break to a labeled switch, and escaped spellings. It reported separate errors for absent targets, a continue to a switch, jumps across a function boundary, and transfers out of `finally`. CSNitrogen gates the labeled form in the grammar itself, so the CSharp14 parser rejects it. Source tests exercise nested loops and switches, embedded statement bodies, the authored label span, and malformed operands.
