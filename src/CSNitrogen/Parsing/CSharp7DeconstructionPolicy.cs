using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp7DeconstructionPolicy
{
    internal static string? CheckTarget(SyntaxTree tree, int target, bool directAssignmentTarget = true)
    {
        if (directAssignmentTarget ? TryGetVarInvocation(tree, target, out _) : IsImplicitDeclaration(tree, target))
            return "A var deconstruction declaration requires two or more designations and a simple assignment in a statement or for initializer.";

        int operand = target;
        while (ParenthesizedExpressionExpression.Is(tree, operand))
            operand = ParenthesizedExpressionExpression.Create(tree, operand).Value.Index;

        if (!TupleExpressionExpression.Is(tree, operand))
            return null;
        if (operand != target)
            return "A tuple assignment target cannot have extra parentheses around the tuple.";

        foreach (var element in TupleExpressionExpression.Create(tree, operand).Items)
        {
            if (element.Name.HasValue)
                return "A tuple assignment target cannot contain an element name.";
            string? nested = CheckTarget(tree, element.Value.Index, directAssignmentTarget: false);
            if (nested is not null) return nested;
        }
        return null;
    }

    internal static bool IsImplicitDeclaration(SyntaxTree tree, int node)
    {
        if (!TryGetVarInvocation(tree, node, out var call) || call.Args.Index < 0 || call.Args.Items.Count < 2) return false;
        foreach (var argument in call.Args.Items)
            if (argument.Name.HasValue || argument.Mode.HasValue || !IsDesignation(tree, argument.Value.Index)) return false;
        return true;
    }

    // The expression grammar sees a direct var(...) lvalue as an invocation when no declaration statement consumes it.
    private static bool TryGetVarInvocation(SyntaxTree tree, int node, out InvocationExpressionExpression call) =>
        SyntaxView.TryCast<InvocationExpressionExpression>(tree, node, out call) &&
        NameExpressionExpression.Is(tree, call.Target.Index) && tree.GetText(call.Target.Index).SequenceEqual("var");

    private static bool IsDesignation(SyntaxTree tree, int node)
    {
        if (NameExpressionExpression.Is(tree, node)) return true;
        if (!TupleExpressionExpression.Is(tree, node)) return false;
        foreach (var element in TupleExpressionExpression.Create(tree, node).Items)
            if (element.Name.HasValue || !IsDesignation(tree, element.Value.Index)) return false;
        return true;
    }
}
