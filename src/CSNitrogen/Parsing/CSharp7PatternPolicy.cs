using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp7PatternPolicy
{
    internal static string? Check(SyntaxTree tree, int node, string kind, Version version)
    {
        if (kind == "IncompleteNotPattern")
            return "A negated pattern requires an operand.";

        if (kind == "DeclarationPattern")
            return tree.ChildCount(node) > 0 ? CheckType(tree, DeclarationPatternNode.Create(tree, node).Type.Index, declaration: true) : null;

        if (kind == "DesignationFreeTypePattern")
            return tree.ChildCount(node) > 0 ? CheckType(tree, DesignationFreeTypePatternNode.Create(tree, node).Type.Index) : null;

        if (kind is ("PropertyPattern" or "PositionalPattern"))
        {
            if (tree.ChildCount(node) == 0) return null;
            var type = kind == "PropertyPattern"
                ? PropertyPatternNode.Create(tree, node).Type
                : PositionalPatternNode.Create(tree, node).Type;
            if (!type.HasValue || tree.ChildCount(type.Value.Index) == 0) return null;
            return CheckType(tree, type.Value.Value.Index);
        }

        if (tree.ChildCount(node) == 0) return null;
        int value = kind switch
        {
            "ConstantSubpattern" => ConstantSubpatternNode.Create(tree, node).Value.Index,
            "IsConstantPatternExpression" => IsConstantPatternExpressionExpression.Create(tree, node).Pattern.Index,
            "GuardedConstantSwitchLabel" => GuardedConstantSwitchLabelSwitchLabelExtension.Create(tree, node).Value.Index,
            _ => LegacyCaseValue(tree, node),
        };
        while (ParenthesizedExpressionExpression.Is(tree, value))
            value = ParenthesizedExpressionExpression.Create(tree, value).Value.Index;
        if (TupleExpressionExpression.Is(tree, value))
            return "This pattern requires positional-pattern support.";
        if (InvocationExpressionExpression.Is(tree, value))
        {
            int target = InvocationExpressionExpression.Create(tree, value).Target.Index;
            if (version.Major < 8 || !NameExpressionExpression.Is(tree, target) ||
                !tree.GetText(target).SequenceEqual("nameof"))
                return "This pattern requires positional-pattern support.";
        }
        if (AssignmentExpressionExpression.Is(tree, value) || RefAssignmentExpressionExpression.Is(tree, value) ||
            NullCoalescingAssignmentExpressionExpression.Is(tree, value) ||
            UnsignedRightShiftAssignmentExpressionExpression.Is(tree, value) || LambdaExpressionExpression.Is(tree, value) ||
            StaticLambdaExpressionExpression.Is(tree, value))
            return "A constant pattern cannot be an assignment or lambda expression.";
        if (NullForgivingExpressionExpression.Is(tree, value))
            return "A constant pattern cannot use the null-forgiving operator.";
        if (DefaultLiteralExpressionExpression.Is(tree, value))
            return "A default literal cannot be used as a constant pattern.";
        return null;
    }

    private static string? CheckType(SyntaxTree tree, int operand, bool declaration = false)
    {
        if (CSharp8NullablePolicy.IsAnnotatedArray(tree, operand))
            return CSharp8NullablePolicy.IsAnnotatedReference(tree, operand)
                ? (declaration ? "A declaration pattern cannot test a nullable type." : "A pattern cannot test a nullable type.")
                : null;
        if (!SyntaxView.TryCast<TypeSyntaxTypeReference>(tree, operand, out var type) ||
            tree.ChildCount(type.Index) < 2 || type.Element.Index < 0)
            return null;
        string element = tree.Language!.GetKindName(tree.Kind(type.Element.Index));
        string subject = declaration ? "A declaration pattern" : "A pattern";
        if (element == "NullableTypeName" && type.Ranks.Count == 0)
            return $"{subject} cannot test a nullable type.";
        if (element is ("PointerTypeName" or "VoidPointerTypeName" or "FunctionPointerTypeName") && type.Ranks.Count == 0)
            return $"{subject} cannot test a pointer type.";
        if (tree.GetText(operand).StartsWith("(", StringComparison.Ordinal) &&
            (element != "TupleTypeName" || type.Ranks.Count == 0))
            return $"{subject} cannot use a tuple type directly.";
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
