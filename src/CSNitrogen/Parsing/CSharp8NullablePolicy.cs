using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp8NullablePolicy
{
    internal static int WithoutParentheses(SyntaxTree tree, int node)
    {
        while (ParenthesizedExpressionExpression.Is(tree, node) && tree.ChildCount(node) >= 2)
            node = ParenthesizedExpressionExpression.Create(tree, node).Value.Index;
        return node;
    }

    internal static bool LastRankIsAnnotated(SyntaxTree tree, AnnotatedArrayTypeNode type)
    {
        if (type.Index < 0 || tree.ChildCount(type.Index) < 4) return false;
        return type.Rest.Count == 0 || AnnotatedArrayRankNode.Is(tree, type.Rest[type.Rest.Count - 1].Index);
    }

    internal static bool IsAnnotatedArray(SyntaxTree tree, int node) =>
        AnnotatedArrayTypeNameTypeReference.Is(tree, node);

    internal static bool IsAnnotatedReference(SyntaxTree tree, int node)
    {
        if (node < 0 || tree.ChildCount(node) == 0) return false;
        if (AnnotatedArrayTypeNameTypeReference.Is(tree, node))
            return LastRankIsAnnotated(tree, AnnotatedArrayTypeNameTypeReference.Create(tree, node).Value);
        if (TypeSyntaxTypeReference.Is(tree, node))
        {
            var type = TypeSyntaxTypeReference.Create(tree, node);
            return type.Ranks.Count == 0 && IsAnnotatedReference(tree, type.Element.Index);
        }

        return TryGetNullableElement(tree, node, out int element) && tree.GetText(element) is ("string" or "object");
    }

    internal static bool AllowsNullableNamedConstraint(SyntaxTree tree, int node)
    {
        if (!TryGetNullableElement(tree, node, out int element)) return false;
        var text = tree.GetText(element);
        return !text.StartsWith("(", StringComparison.Ordinal) && text is not
            ("bool" or "byte" or "sbyte" or "short" or "ushort" or "int" or "uint" or "long" or "ulong" or
             "char" or "float" or "double" or "decimal");
    }

    private static bool TryGetNullableElement(SyntaxTree tree, int node, out int element)
    {
        element = SyntaxTree.NoNode;
        if (!NullableTypeNameTypeBase.Is(tree, node) || tree.ChildCount(node) == 0) return false;
        var type = NullableTypeNameTypeBase.Create(tree, node).Value;
        if (type.Index < 0 || tree.ChildCount(type.Index) == 0) return false;
        element = type.Element.Index;
        return element >= 0;
    }
}
