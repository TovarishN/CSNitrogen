using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharpStackAllocationPolicy
{
    internal static string? GetError(SyntaxTree tree, int node, Version version)
    {
        bool legacyPlacement = version.Major < 7 || version.Major == 7 && version.Minor < 2;
        if (legacyPlacement)
            return IsLocalInitializer(tree, node)
                ? null
                : "The supported C# 1 stackalloc form requires a direct local variable initializer.";

        for (int ancestor = tree.Parent(node); ancestor >= 0; ancestor = tree.Parent(ancestor))
        {
            string kind = Kind(tree, ancestor);
            if (kind is "SynchronousLocalFunction" or "AsynchronousLocalFunction" or "ExternLocalFunction" or "LambdaExpression" or "AnonymousMethodExpression" or "StaticLambdaExpression" or "StaticAnonymousMethodExpression")
                break;
            if (kind is "CatchClause" or "FinallyClause")
                return "Stack allocation is prohibited in a catch or finally clause.";
        }

        if (version.Major >= 8)
            return null;

        int value = EnclosingConditionalArm(tree, node);
        return IsLocalInitializer(tree, value) || IsSimpleAssignmentStatementValue(tree, value)
            ? null
            : "Stack allocation requires a local initializer or a simple assignment statement, either directly or in a conditional arm.";
    }

    private static int EnclosingConditionalArm(SyntaxTree tree, int node)
    {
        int parent = tree.Parent(node);
        if (parent >= 0 && ConditionalExpressionExpression.Is(tree, parent) &&
            ConditionalExpressionExpression.Create(tree, parent).True.Index == node)
            return parent;
        if (parent >= 0 && ConditionalOperandNode.Is(tree, parent))
        {
            int conditional = tree.Parent(parent);
            if (conditional >= 0 && ConditionalExpressionExpression.Is(tree, conditional) &&
                ConditionalExpressionExpression.Create(tree, conditional).False.Index == parent &&
                ConditionalOperandNode.Create(tree, parent).Value.Index == node)
                return conditional;
        }
        return node;
    }

    private static bool IsLocalInitializer(SyntaxTree tree, int node)
    {
        int parent = tree.Parent(node);
        if (parent < 0)
            return false;
        int owner = tree.Parent(parent);
        // Nitrogen inlines the choice-only VariableInitializer rule.
        bool direct = Kind(tree, parent) == "VariableInitializer" ||
            (Kind(tree, parent) == "Group" && owner >= 0 && Kind(tree, owner) == "VariableDeclarator");
        if (!direct)
            return false;
        for (int ancestor = parent; ancestor >= 0; ancestor = tree.Parent(ancestor))
        {
            string kind = Kind(tree, ancestor);
            if (kind is "FieldDeclaration" or "EventFieldDeclaration")
                return false;
            if (kind is "StandardStatement" or "ForStatement" or "UsingStatement")
                return true;
        }
        return false;
    }

    private static bool IsSimpleAssignmentStatementValue(SyntaxTree tree, int node)
    {
        int parent = tree.Parent(node);
        if (parent < 0 || !AssignmentExpressionExpression.Is(tree, parent))
            return false;
        var assignment = AssignmentExpressionExpression.Create(tree, parent);
        if (assignment.Value.Index != node || assignment.Operator.Index < 0 ||
            !tree.GetText(assignment.Operator.Index).SequenceEqual("="))
            return false;
        int statement = tree.Parent(parent);
        if (statement < 0 || !StatementExpressionNode.Is(tree, statement))
            return false;
        int owner = tree.Parent(statement);
        return owner >= 0 && ExpressionStatementNode.Is(tree, owner);
    }

    private static string Kind(SyntaxTree tree, int node) => tree.Language!.GetKindName(tree.Kind(node));
}
