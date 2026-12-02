# CSharp8 source contract

CSharp8 is a partial syntax profile.

Null-coalescing assignment begins in C# 8. The selectable module exposes a typed `??=` expression with target, operator and value children. It uses assignment precedence and associates to the right, so `a ??= b ?? c` has an ordinary null-coalescing expression as its value. The syntax policy applies existing assignment-context and target-shape checks. The C# 8 change to ordinary `??` for unconstrained type parameters uses the existing expression grammar. Writability, operand types, conversions and short-circuit evaluation require semantic analysis. [C# 8 proposal](https://github.com/dotnet/csharplang/blob/main/proposals/csharp-8.0/null-coalescing-assignment.md) · [Parser witnesses](../../tests/CSNitrogen.Tests/Syntax/CSharp8NullCoalescingAssignmentTests.cs) · [Compiler observations](../../tests/CSNitrogen.Oracle.Tests/CSharp8OperatorObservationTests.cs)
