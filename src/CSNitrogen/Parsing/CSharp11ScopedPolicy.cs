using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp11ScopedPolicy
{
    internal static bool IsEnabled(SyntaxTree tree) =>
        tree.Language!.Modules.Any(module => module.Name == "CSharp.ScopedDeclarations");

    internal static bool IsScopedValueLocal(SyntaxTree tree, int node, string kind) => kind switch
    {
        "ScopedValueDeclaration" => true,
        "ForeachStatement" => ForeachStatementNode.Create(tree, node).Scope.HasValue,
        "UsingResourceDeclaration" => UsingResourceDeclarationNode.Create(tree, node).Scope.HasValue,
        "DeconstructionVariable" => DeconstructionVariableNode.Create(tree, node).Scope.HasValue,
        "OutVariableDeclarationPrefix" => OutVariableDeclarationPrefixOutVariablePrefix.Create(tree, node).Scope.HasValue,
        _ => false,
    };

    internal static void Check(SyntaxTree tree, Version version, List<ParseIssue> issues)
    {
        if (!IsEnabled(tree)) return;

        string Kind(int node) => tree.Language!.GetKindName(tree.Kind(node));
        void Error(int node, string message) =>
            issues.Add(CSharpDeclarationPolicy.DeclarationError(message, tree.Span(node)));

        bool KnownNonRefLikeType(int node)
        {
            if (CSharp8NullablePolicy.IsAnnotatedArray(tree, node)) return true;
            if (!TypeSyntaxTypeReference.Is(tree, node)) return false;
            var type = TypeSyntaxTypeReference.Create(tree, node);
            if (type.Ranks.Count > 0) return true;
            int element = type.Element.Index;
            if (element < 0) return false;
            return Kind(element) switch
            {
                "BuiltinTypeName" or "PointerTypeName" or "VoidPointerTypeName" or
                    "FunctionPointerTypeName" or "TupleTypeName" => true,
                "NullableTypeName" => !CSharp8NullablePolicy.AllowsNullableNamedConstraint(tree, element) ||
                    CSharp8NullablePolicy.IsAnnotatedReference(tree, element),
                _ => false,
            };
        }

        bool CheckScope(int annotation, int valueType = SyntaxTree.NoNode)
        {
            if (annotation < 0) return false;
            if (version.Major < 11)
            {
                issues.Add(CSharpSyntaxPolicy.UnavailableFeature("Scoped declarations require C# 11.", tree.Span(annotation)));
                return false;
            }
            if (KnownNonRefLikeType(valueType))
                Error(annotation, "A by-value scoped declaration requires a ref struct type.");
            return true;
        }

        bool CheckAnnotation(Optional<ScopedAnnotationNode> scope, int valueType) =>
            scope.HasValue && CheckScope(scope.Value.Index, valueType);

        bool IsOperatorParameter(int node)
        {
            for (int parent = tree.Parent(node); parent >= 0; parent = tree.Parent(parent))
                if (ParameterListNode.Is(tree, parent))
                {
                    int declaration = tree.Parent(parent);
                    return declaration >= 0 && Kind(declaration) is "OperatorDeclaration" or "ConversionDeclaration";
                }
            return false;
        }

        for (int node = 0; node < tree.NodeCount; node++)
        {
            switch (Kind(node))
            {
                case "FixedParameter":
                    var parameter = FixedParameterNode.Create(tree, node);
                    if (!CheckAnnotation(parameter.Scope, parameter.Mode.HasValue ? SyntaxTree.NoNode : parameter.Type.Index) ||
                        !parameter.Mode.HasValue) break;
                    int mode = parameter.Mode.Value.Index;
                    if (Kind(mode) is "RefThisParameter" or "InThisParameter" or "RefReadonlyThisParameter")
                        Error(mode, "An extension receiver must put this before scoped.");
                    if (tree.GetText(mode) is ("ref" or "out") && IsOperatorParameter(node))
                        Error(mode, "An operator parameter cannot be passed by ref or out.");
                    break;
                case "ExtensionBlockReceiver":
                    var receiver = ExtensionBlockReceiverNode.Create(tree, node);
                    CheckAnnotation(receiver.Scope, receiver.Mode.HasValue ? SyntaxTree.NoNode : receiver.Type.Index);
                    break;
                case "AnonymousParameter":
                    var anonymous = AnonymousParameterNode.Create(tree, node);
                    CheckAnnotation(anonymous.Scope, anonymous.Mode.HasValue ? SyntaxTree.NoNode : anonymous.Type.Index);
                    break;
                case "ScopedValueDeclaration":
                    var local = ScopedValueDeclarationNode.Create(tree, node);
                    CheckScope(local.Scope.Index, local.Value.Type.Index);
                    break;
                case "ScopedReferenceDeclaration":
                    CheckScope(ScopedReferenceDeclarationNode.Create(tree, node).Scope.Index);
                    break;
                case "ForeachStatement":
                    var loop = ForeachStatementNode.Create(tree, node);
                    CheckAnnotation(loop.Scope, loop.Type.Index);
                    break;
                case "ScopedReferenceForeach":
                    CheckScope(ScopedReferenceForeachNode.Create(tree, node).Scope.Index);
                    break;
                case "UsingResourceDeclaration":
                    var resource = UsingResourceDeclarationNode.Create(tree, node);
                    CheckAnnotation(resource.Scope, resource.Type.Index);
                    break;
                case "DeconstructionVariable":
                    var element = DeconstructionVariableNode.Create(tree, node);
                    if (CheckAnnotation(element.Scope, element.Type.Index) && element.Name.Index >= 0 &&
                        tree.GetText(element.Name.Index).SequenceEqual("_"))
                        Error(element.Scope.Value.Index, "A discard cannot be declared scoped.");
                    break;
                case "OutVariableDeclarationPrefix":
                    var prefix = OutVariableDeclarationPrefixOutVariablePrefix.Create(tree, node);
                    if (CheckAnnotation(prefix.Scope, prefix.Type.Index) &&
                        ArgumentNode.Is(tree, tree.Parent(node)))
                    {
                        var argument = ArgumentNode.Create(tree, tree.Parent(node));
                        if (argument.Value.Index >= 0 && tree.GetText(argument.Value.Index).SequenceEqual("_"))
                            Error(prefix.Scope.Value.Index, "A discard cannot be declared scoped.");
                    }
                    break;
            }
        }
    }
}
