using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp8InterfacePolicy
{
    internal static void Check(SyntaxTree tree, int node, Version version, Action<int, string> error)
    {
        if (tree.ChildCount(node) == 0) return;
        bool outerNew = HasOuterNew(tree, node);
        if (InterfaceNestedTypeInterfaceMemberExtension.Is(tree, node))
        {
            CheckNestedType(tree, InterfaceNestedTypeInterfaceMemberExtension.Create(tree, node).Value.Index, outerNew, error);
            return;
        }

        var member = ExtendedInterfaceMemberInterfaceMemberExtension.Create(tree, node).Value;
        if (member.Index < 0 || tree.ChildCount(member.Index) < 3) return;
        int body = member.Body.Index;
        if (body < 0 || tree.ChildCount(body) == 0) return;
        string kind = Kind(tree, body);
        var modifiers = new HashSet<string>(StringComparer.Ordinal);
        if (outerNew) modifiers.Add("new");
        foreach (var modifier in member.Modifiers)
            if (!modifiers.Add(tree.GetText(modifier.Index).ToString()))
                error(modifier.Index, "An interface member modifier can occur only once.");

        bool isStatic = modifiers.Contains("static");
        bool isAbstract = modifiers.Contains("abstract");
        bool isExtern = modifiers.Contains("extern");
        bool isVirtual = modifiers.Contains("virtual");
        bool isSealed = modifiers.Contains("sealed");
        bool isPartial = modifiers.Contains("partial");
        bool hasProtected = modifiers.Contains("protected");
        bool hasPrivate = modifiers.Contains("private");
        bool isPrivate = hasPrivate && !hasProtected;
        var memberAccess = EffectiveAccess(hasPrivate, hasProtected, modifiers.Contains("internal"));
        int accessCount = modifiers.Count(modifier => modifier is ("public" or "private" or "protected" or "internal"));
        if (accessCount > 1 && !(accessCount == 2 && hasProtected && (hasPrivate || modifiers.Contains("internal"))))
            error(body, "These interface member accessibility modifiers cannot be combined.");
        bool HasBody(int index) => index >= 0 && !tree.GetText(index).SequenceEqual(";");
        bool hasBody = false;
        bool explicitName = false;
        SyntaxList<AccessorNode> accessors = new(tree, SyntaxTree.NoNode);

        switch (kind)
        {
            case "ConstantMember":
            case "FieldDeclaration":
                if (kind == "FieldDeclaration" && !isStatic)
                    error(body, "Fields in interfaces must be static.");
                if (modifiers.Overlaps(["abstract", "virtual", "sealed", "override", "extern", "async", "partial"]) ||
                    kind == "ConstantMember" && modifiers.Overlaps(["static", "readonly", "volatile"]))
                    error(body, "This modifier is unavailable on an interface field or constant.");
                return;
            case "ConstructorDeclaration":
                if (!isStatic || modifiers.Any(modifier => modifier is not ("static" or "extern" or "unsafe")))
                    error(body, "An interface constructor must be static and can also declare extern or unsafe.");
                bool hasConstructorBody = HasBody(ConstructorDeclarationNode.Create(tree, body).Body.Index);
                if (isExtern && hasConstructorBody)
                    error(body, "An extern interface constructor cannot have a body.");
                if (!isExtern && !hasConstructorBody)
                    error(body, "A static interface constructor requires a body or extern.");
                return;
            case "DestructorDeclaration":
                error(body, "Interfaces cannot declare finalizers.");
                return;
            case "OperatorDeclaration":
                var op = OperatorDeclarationNode.Create(tree, body);
                if (!isStatic || modifiers.Overlaps(["private", "protected", "internal"]) ||
                    op.Operator.Index >= 0 && tree.GetText(op.Operator.Index) is "==" or "!=")
                    error(body, "A C# 8 interface operator must be public and static and cannot be an equality operator.");
                if (op.Operator.Index >= 0 && op.Parameters.Index >= 0 &&
                    !ValidOperatorArity(tree, op.Parameters, tree.GetText(op.Operator.Index)))
                    error(op.Parameters.Index, "An interface operator requires the parameter count of its operator token.");
                hasBody = HasBody(op.Body.Index);
                break;
            case "ConversionDeclaration":
                error(body, "C# 8 interfaces cannot declare conversion operators.");
                return;
            case "MethodDeclaration":
                var method = MethodDeclarationNode.Create(tree, body);
                explicitName = IsQualified(method.Name, method.NamePrefix.HasValue, method.NameExtension.HasValue);
                hasBody = HasBody(method.Body.Index);
                break;
            case "PropertyDeclaration":
                var property = PropertyDeclarationNode.Create(tree, body);
                explicitName = IsQualified(property.Name, property.NamePrefix.HasValue, property.NameExtension.HasValue);
                accessors = property.Accessors;
                if (!isStatic && property.Initializer.HasValue)
                    error(property.Initializer.Value.Index, "An interface property initializer requires a static property.");
                break;
            case "IndexerDeclaration":
                var indexer = IndexerDeclarationNode.Create(tree, body);
                explicitName = indexer.Name.Index >= 0 && !tree.GetText(indexer.Name.Index).SequenceEqual("this");
                accessors = indexer.Accessors;
                break;
            case "ExpressionBodiedProperty":
                var arrowProperty = ExpressionBodiedPropertyMemberDeclarationExtension.Create(tree, body);
                explicitName = IsQualified(arrowProperty.Name, arrowProperty.NamePrefix.HasValue, arrowProperty.NameExtension.HasValue);
                hasBody = HasBody(arrowProperty.Body.Index);
                break;
            case "ExpressionBodiedIndexer":
                var arrowIndexer = ExpressionBodiedIndexerMemberDeclarationExtension.Create(tree, body);
                explicitName = arrowIndexer.Name.Index >= 0 && !tree.GetText(arrowIndexer.Name.Index).SequenceEqual("this");
                hasBody = HasBody(arrowIndexer.Body.Index);
                break;
            case "EventPropertyDeclaration":
                var customEvent = EventPropertyDeclarationNode.Create(tree, body);
                explicitName = IsQualified(customEvent.Name, customEvent.NamePrefix.HasValue, customEvent.NameExtension.HasValue);
                hasBody = true;
                break;
            case "ExpressionBodiedEventProperty":
                var arrowEvent = ExpressionBodiedEventPropertyMemberDeclarationExtension.Create(tree, body);
                explicitName = IsQualified(arrowEvent.Name, arrowEvent.NamePrefix.HasValue, arrowEvent.NameExtension.HasValue);
                hasBody = true;
                break;
            case "EventFieldDeclaration":
                if (!isStatic || isExtern)
                    foreach (var variable in EventFieldDeclarationNode.Create(tree, body).Variables.Variables)
                        if (variable.Initializer.HasValue)
                            error(variable.Initializer.Value.Index, "An interface event initializer requires a static non-extern event.");
                break;
        }

        bool hasSemicolonAccessor = false;
        int privateAccessor = SyntaxTree.NoNode;
        foreach (var accessor in accessors)
        {
            if (HasBody(accessor.Body.Index)) hasBody = true;
            else hasSemicolonAccessor = true;
            if (!accessor.Modifiers.HasValue) continue;
            int modifier = accessor.Modifiers.Value.Index;
            if (!AccessorAccessibilityAccessorModifiers.Is(tree, modifier) &&
                !PrivateProtectedAccessorAccessibilityAccessorModifiers.Is(tree, modifier)) continue;
            var text = tree.GetText(modifier);
            var accessorAccess = EffectiveAccess(HasAccessWord(text, "private"), HasAccessWord(text, "protected"),
                HasAccessWord(text, "internal"));
            if (accessorAccess == Access.Private) privateAccessor = modifier;
            if (accessCount <= 2 && !Narrows(memberAccess, accessorAccess))
                error(modifier, "The accessor must be more restrictive than its interface member.");
        }

        if (modifiers.Contains("override"))
            error(body, "Interface member declarations cannot use the override modifier.");
        bool hasExtendedPartialSignature = version.Major >= 9 && kind == "MethodDeclaration" && isPartial && accessCount > 0;
        if (isPartial && outerNew && !hasExtendedPartialSignature)
            error(body, version.Major >= 9
                ? "A partial interface method with the new modifier requires explicit accessibility."
                : "A partial interface method cannot declare the new modifier.");
        if (isStatic && (isAbstract || isVirtual || isSealed || explicitName))
            error(body, "This static interface member form requires a later C# capability.");
        if (isStatic && kind is ("IndexerDeclaration" or "ExpressionBodiedIndexer"))
            error(body, "An interface indexer must be an instance member.");
        if (explicitName && (accessCount > 0 || isVirtual || isSealed || modifiers.Contains("new")))
            error(body, "Explicit interface implementations cannot declare accessibility, virtual, sealed or new modifiers.");
        if (isPrivate && (isAbstract || isVirtual || isSealed))
            error(body, "A private interface member cannot be abstract, virtual or sealed.");
        if (isAbstract && (isVirtual || isExtern))
            error(body, "An abstract interface member cannot be virtual or extern.");
        if (isSealed && (isAbstract || isVirtual))
            error(body, "A sealed interface member cannot be abstract or virtual.");
        if (hasBody && (isAbstract || isExtern))
            error(body, "An abstract or extern interface member cannot have a body.");
        if (hasBody && hasSemicolonAccessor)
            error(body, "An interface property or indexer cannot mix implemented and bodyless accessors.");
        if (!hasBody && !isExtern && !isStatic && privateAccessor >= 0)
            error(privateAccessor, "An abstract interface property or indexer cannot have a private accessor.");
        if (!hasBody && modifiers.Contains("async"))
            error(body, "An async interface member requires a body.");

        bool staticStorage = isStatic && kind is ("PropertyDeclaration" or "EventFieldDeclaration");
        if (!hasBody && !isExtern && !staticStorage && !hasExtendedPartialSignature &&
            (isStatic && !isPartial || isPrivate || isVirtual || isSealed || explicitName && !isAbstract))
            error(body, "This interface member requires an implementation body.");
        if (modifiers.Overlaps(["volatile", "readonly"]))
            error(body, "This modifier is unavailable on an interface function member.");
    }

    private static bool ValidOperatorArity(SyntaxTree tree, ParameterListNode parameters, ReadOnlySpan<char> token)
    {
        if (tree.ChildCount(parameters.Index) < 2) return false;
        int items = parameters.Items.Index;
        if (items < 0) return false;

        int count = 0;
        var pending = new Stack<int>();
        pending.Push(items);
        while (pending.TryPop(out int node))
        {
            if (ParameterArrayNode.Is(tree, node) ||
                AnnotatedParameterArrayAdditionalParameterArray.Is(tree, node)) return false;
            if (FixedParameterNode.Is(tree, node))
            {
                count++;
                continue;
            }

            for (int slot = 0; slot < tree.ChildCount(node); slot++)
            {
                int child = tree.Child(node, slot);
                if (child >= 0) pending.Push(child);
            }
        }

        return token switch
        {
            "+" or "-" => count is 1 or 2,
            "!" or "~" or "++" or "--" or "true" or "false" => count == 1,
            _ => count == 2,
        };
    }

    private enum Access { Private, PrivateProtected, Internal, Protected, ProtectedInternal, Public }

    private static Access EffectiveAccess(bool isPrivate, bool isProtected, bool isInternal) =>
        (isPrivate, isProtected, isInternal) switch
        {
            (true, true, _) => Access.PrivateProtected,
            (_, true, true) => Access.ProtectedInternal,
            (_, true, _) => Access.Protected,
            (true, _, _) => Access.Private,
            (_, _, true) => Access.Internal,
            _ => Access.Public,
        };

    private static bool Narrows(Access member, Access accessor) =>
        member != accessor && (member == Access.Public || accessor == Access.Private ||
            accessor == Access.PrivateProtected && member is (Access.Protected or Access.Internal or Access.ProtectedInternal) ||
            member == Access.ProtectedInternal && accessor is (Access.Protected or Access.Internal));

    private static bool HasAccessWord(ReadOnlySpan<char> text, string word) =>
        text.StartsWith(word, StringComparison.Ordinal) || text.EndsWith(word, StringComparison.Ordinal);

    private static bool HasOuterNew(SyntaxTree tree, int node)
    {
        int outer = tree.Parent(node);
        return outer >= 0 && InterfaceMemberNode.Is(tree, outer) &&
            tree.ChildCount(outer) >= 2 && tree.Child(outer, 1) >= 0;
    }

    private static bool IsQualified(QualifiedNameNode name, bool prefix, bool suffix) =>
        prefix || suffix || name.Parts.Count > 1;

    private static string Kind(SyntaxTree tree, int node) => tree.Language!.GetKindName(tree.Kind(node));

    private static void CheckNestedType(SyntaxTree tree, int declaration, bool outerNew, Action<int, string> error)
    {
        if (declaration < 0 || tree.ChildCount(declaration) == 0) return;
        int node = tree.Child(declaration, 0);
        if (node < 0 || tree.ChildCount(node) < 2) return;
        string kind = Kind(tree, node);
        var modifiers = kind switch
        {
            "ClassDeclaration" => ClassDeclarationNode.Create(tree, node).Modifiers,
            "RecordDeclaration" => RecordDeclarationNode.Create(tree, node).Modifiers,
            "StructDeclaration" => StructDeclarationNode.Create(tree, node).Modifiers,
            "InterfaceDeclaration" => InterfaceDeclarationNode.Create(tree, node).Modifiers,
            "EnumDeclaration" => EnumDeclarationNode.Create(tree, node).Modifiers,
            "NamedBaseEnumDeclaration" => NamedBaseEnumDeclarationNode.Create(tree, node).Modifiers,
            "DelegateDeclaration" => DelegateDeclarationNode.Create(tree, node).Modifiers,
            _ => new SyntaxList<ModifierNode>(tree, SyntaxTree.NoNode),
        };
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (outerNew) seen.Add("new");
        foreach (var modifier in modifiers)
        {
            string name = tree.GetText(modifier.Index).ToString();
            if (!seen.Add(name))
                error(modifier.Index, "A nested interface type modifier can occur only once.");
            bool allowed = name is "new" or "public" or "private" or "protected" or "internal" or "unsafe" ||
                kind switch
                {
                    "ClassDeclaration" => name is "abstract" or "sealed" or "static" or "partial",
                    "RecordDeclaration" => CSharpDeclarationPolicy.IsRecordStruct(tree, node)
                        ? name is "readonly" or "partial"
                        : name is "abstract" or "sealed" or "partial",
                    "StructDeclaration" => name is "readonly" or "ref" or "partial",
                    "InterfaceDeclaration" => name == "partial",
                    _ => false,
                };
            if (!allowed) error(modifier.Index, "This modifier is unavailable on the nested type.");
        }

        if (kind is not ("ClassDeclaration" or "StructDeclaration" or "EnumDeclaration" or "NamedBaseEnumDeclaration" or "RecordDeclaration"))
            return;
        for (int parent = tree.Parent(declaration); parent >= 0; parent = tree.Parent(parent))
        {
            if (!InterfaceDeclarationNode.Is(tree, parent) || tree.ChildCount(parent) < 5) continue;
            var parameters = InterfaceDeclarationNode.Create(tree, parent).TypeParameters;
            if (!parameters.HasValue || !GenericParametersTypeParameters.Is(tree, parameters.Value.Index)) continue;
            foreach (var parameter in GenericParametersTypeParameters.Create(tree, parameters.Value.Index).Items)
                if (parameter.Variance.HasValue)
                {
                    error(node, "A class, struct or enum cannot be nested within a variant interface.");
                    return;
                }
        }
    }
}
