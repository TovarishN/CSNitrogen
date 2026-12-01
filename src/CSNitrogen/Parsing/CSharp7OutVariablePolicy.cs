using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp7OutVariablePolicy
{
    internal static bool RequiresCSharp73(SyntaxTree tree, int node)
    {
        var argument = ArgumentNode.Create(tree, node);
        if (!argument.Mode.HasValue || !OutVariableDeclarationPrefixOutVariablePrefix.Is(tree, argument.Mode.Value.Index) ||
            argument.Value.Index < 0 ||
            tree.GetText(argument.Value.Index).SequenceEqual("_")) return false;

        bool Within(int root)
        {
            for (int current = node; current >= 0; current = tree.Parent(current))
                if (current == root) return true;
            return false;
        }

        bool inJoinSource = false;
        for (int owner = tree.Parent(node); owner >= 0; owner = tree.Parent(owner))
        {
            switch (tree.Language!.GetKindName(tree.Kind(owner)))
            {
                case "JoinClause":
                    inJoinSource = Within(JoinClauseNode.Create(tree, owner).Source.Index);
                    break;
                case "QueryExpression":
                    if (!inJoinSource && !Within(QueryExpressionExpression.Create(tree, owner).From.Index))
                        return true;
                    inJoinSource = false;
                    break;
                case "ConstructorDeclaration":
                    var initializer = ConstructorDeclarationNode.Create(tree, owner).Initializer;
                    return initializer.HasValue && Within(initializer.Value.Index);
                case "FieldDeclaration":
                case "EventFieldDeclaration":
                case "ConstantMember":
                case "EnumMember":
                case "PropertyInitializer":
                    return true;
                case "LambdaExpression":
                case "AnonymousMethodExpression":
                case "SynchronousLocalFunction":
                case "AsynchronousLocalFunction":
                case "MethodDeclaration":
                case "Accessor":
                case "EventAccessor":
                case "ArrowEventAccessor":
                case "ExpressionBodiedIndexer":
                case "ExpressionBodiedProperty":
                case "AttributeSection":
                    return false;
            }
        }
        return false;
    }
}
