using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp7PatternPolicy
{
    internal static string? Check(SyntaxTree tree, int node, string kind)
    {
        if (kind == "DeclarationPattern")
        {
            int operand = DeclarationPatternNode.Create(tree, node).Type.Index;
            if (CSharp8NullablePolicy.IsAnnotatedArray(tree, operand))
                return CSharp8NullablePolicy.IsAnnotatedReference(tree, operand)
                    ? "A declaration pattern cannot test a nullable type."
                    : null;
            if (!SyntaxView.TryCast<TypeSyntaxTypeReference>(tree, operand, out var type) || type.Element.Index < 0)
                return null;
            string element = tree.Language!.GetKindName(tree.Kind(type.Element.Index));
            if (element == "NullableTypeName" && type.Ranks.Count == 0)
                return "A declaration pattern cannot test a nullable type.";
            if (element is ("PointerTypeName" or "VoidPointerTypeName") && type.Ranks.Count == 0)
                return "A declaration pattern cannot test a pointer type.";
            if (tree.GetText(operand).StartsWith("(", StringComparison.Ordinal) &&
                (element != "TupleTypeName" || type.Ranks.Count == 0))
                return "A declaration pattern cannot use a tuple type directly.";
            return null;
        }

        int value = kind switch
        {
            "IsConstantPatternExpression" => IsConstantPatternExpressionExpression.Create(tree, node).Pattern.Index,
            "GuardedConstantSwitchLabel" => GuardedConstantSwitchLabelSwitchLabelExtension.Create(tree, node).Value.Index,
            _ => LegacyCaseValue(tree, node),
        };
        while (ParenthesizedExpressionExpression.Is(tree, value))
            value = ParenthesizedExpressionExpression.Create(tree, value).Value.Index;
        if (TupleExpressionExpression.Is(tree, value) || InvocationExpressionExpression.Is(tree, value))
            return "This pattern requires positional-pattern support.";
        if (AssignmentExpressionExpression.Is(tree, value) || RefAssignmentExpressionExpression.Is(tree, value) ||
            NullCoalescingAssignmentExpressionExpression.Is(tree, value) || LambdaExpressionExpression.Is(tree, value))
            return "A constant pattern cannot be an assignment or lambda expression.";
        if (NullForgivingExpressionExpression.Is(tree, value))
            return "A constant pattern cannot use the null-forgiving operator.";
        if (DefaultLiteralExpressionExpression.Is(tree, value))
            return "A default literal cannot be used as a constant pattern.";
        return null;
    }

    private static int LegacyCaseValue(SyntaxTree tree, int label)
    {
        if (tree.ChildCount(label) == 0) return SyntaxTree.NoNode;
        int group = tree.Child(label, 0);
        if (group < 0 || tree.ChildCount(group) != 3) return SyntaxTree.NoNode;
        int keyword = tree.Child(group, 0);
        return keyword >= 0 && tree.GetText(keyword).SequenceEqual("case") ? tree.Child(group, 1) : SyntaxTree.NoNode;
    }
}
