# C# 7.0 ref returns and ref locals

1. Compare Roslyn release boundaries for ref local declarations, return statements, expression bodies and return types. Keep ref conditionals and readonly refs in C# 7.2, and ref reassignment and for initializers in C# 7.3.
2. Add a selectable grammar module with dedicated local declaration and return statement nodes. Reuse typed return types, declaration forms and expression bodies through extension points. Keep ref operands in their permitted syntactic positions.
3. Check source-local restrictions using the nearest declaring function or accessor. Cover the older profiles and check that existing ref arguments keep their syntax trees.
4. Verify the full solution in a disposable copy using approval of the candidate ledger for that test only.
