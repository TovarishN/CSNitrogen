using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

/// <summary>Declaration restrictions determined from syntax, without symbol binding.</summary>
internal static class CSharpDeclarationPolicy
{
    internal static ParseIssue DeclarationError(string message, TextSpan span) =>
        new("CSN2010", message, span, IssueCategory.Syntax);

    internal static bool IsRecordStruct(SyntaxTree tree, int node)
    {
        if (node < 0 || !RecordDeclarationNode.Is(tree, node) || tree.ChildCount(node) < 10) return false;
        var kind = RecordDeclarationNode.Create(tree, node).KindKeyword;
        return kind.HasValue && RecordStructKindExplicitRecordKind.Is(tree, kind.Value.Index);
    }

    internal static int FindPartialPropertyModifier(SyntaxTree tree, SyntaxList<ModifierNode> modifiers)
    {
        foreach (var modifier in modifiers)
            if (PartialPropertyModifierModifier.Is(tree, modifier.Index)) return modifier.Index;
        return SyntaxTree.NoNode;
    }

    internal static int CountOperatorParameters(SyntaxTree tree, ParameterListNode parameters,
        Action<FixedParameterNode>? visit = null) =>
        CountParameters(tree, parameters, allowParams: false, visit);

    private static int CountParameters(SyntaxTree tree, ParameterListNode parameters, bool allowParams,
        Action<FixedParameterNode>? visit = null)
    {
        if (parameters.Index < 0 || tree.ChildCount(parameters.Index) < 2) return -1;
        int items = parameters.Items.Index;
        if (items < 0) return -1;

        int count = 0;
        var pending = new Stack<int>();
        pending.Push(items);
        while (pending.TryPop(out int node))
        {
            if (ParameterArrayNode.Is(tree, node) ||
                AnnotatedParameterArrayAdditionalParameterArray.Is(tree, node) ||
                NamedParamsParameterAdditionalParameterArray.Is(tree, node) ||
                ScopedParamsParameterNode.Is(tree, node))
            {
                if (!allowParams) return -1;
                count++;
                continue;
            }
            if (FixedParameterNode.Is(tree, node))
            {
                count++;
                visit?.Invoke(FixedParameterNode.Create(tree, node));
                continue;
            }

            for (int slot = tree.ChildCount(node) - 1; slot >= 0; slot--)
            {
                int child = tree.Child(node, slot);
                if (child >= 0) pending.Push(child);
            }
        }

        return count;
    }

    internal static bool HasStaticOperatorArity(int count, ReadOnlySpan<char> token) => token switch
    {
        "+" or "-" => count is 1 or 2,
        "!" or "~" or "++" or "--" or "true" or "false" => count == 1,
        _ => count == 2,
    };

    internal static bool HasFieldKeyword(SyntaxTree tree) =>
        tree.Language!.Modules.Any(module => module.Name == "CSharp.FieldKeyword");

    internal static bool UsesBackingField(SyntaxTree tree, int node)
    {
        if (node < 0) return false;
        int end = tree.Span(node).End;
        for (int child = node + 1; child < tree.NodeCount && tree.Span(child).Start < end; child++)
            if (BackingFieldExpressionExpression.Is(tree, child)) return true;
        return false;
    }

    internal static bool HasBackingStorage(SyntaxTree tree, PropertyDeclarationNode property)
    {
        if (property.Ref.HasValue) return false;
        foreach (var accessor in property.Accessors)
            if (accessor.Body.Index >= 0 && tree.GetText(accessor.Body.Index).SequenceEqual(";")) return true;
        return UsesBackingField(tree, property.Index);
    }

    public static IReadOnlyList<ParseIssue> Check(SyntaxTree tree, Version version)
    {
        var issues = new List<ParseIssue>();
        var accessors = new Dictionary<int, HashSet<string>>();
        bool beforeCSharp72 = version < new Version(7, 2);
        bool allowsStructInitializers = version.Major >= 10;
        bool hasFileLocalTypes = version.Major >= 11 ||
            tree.Language!.Modules.Any(module => module.Name == "CSharp.FileLocalTypes");
        bool hasRequiredMembers = tree.Language!.Modules.Any(module => module.Name == "CSharp.RequiredMembers");
        bool hasScopedDeclarations = CSharp11ScopedPolicy.IsEnabled(tree);
        bool hasExtensionMembers = tree.Language!.Modules.Any(module => module.Name == "CSharp.ExtensionMembers");
        bool hasExtensionOperators = tree.Language!.Modules.Any(module => module.Name == "CSharp.ExtensionOperators");
        bool hasClosedHierarchies = tree.Language!.Modules.Any(module => module.Name == "CSharp.ClosedHierarchies");
        bool hasFieldKeyword = HasFieldKeyword(tree);
        bool hasImplicitLambdaModifiers = tree.Language!.Modules.Any(module => module.Name == "CSharp.ImplicitLambdaModifiers");
        bool allowsStaticInterfaceMembers = CSharp11StaticInterfacePolicy.IsEnabled(tree, version);
        Dictionary<int, int>? structInitializers = null;
        HashSet<int>? instanceConstructors = null;
        HashSet<int>? parameterlessPrimaryStructConstructors = null;
        List<(int Type, int Initializer)>? emptyPrimaryStructChains = null;
        string Kind(int node) => tree.Language!.GetKindName(tree.Kind(node));
        string Text(int node) { if(node==SyntaxTree.NoNode)return ""; var span=tree.Span(node); return tree.Text.Substring(span.Start,span.Length); }
        // Descends first children; stops at an absent first slot (formerly a zero-width Empty node).
        int FirstLeaf(int node) { while(node!=SyntaxTree.NoNode && tree.ChildCount(node)>0)node=tree.Child(node,0); return node; }
        int Ancestor(int node, params string[] kinds)
        {
            for (int parent=tree.Parent(node);parent>=0;parent=tree.Parent(parent))
                if (kinds.Contains(Kind(parent),StringComparer.Ordinal)) return parent;
            return -1;
        }
        bool IsOperatorParameter(int node)
        {
            int list = Ancestor(node, "ParameterList", "IndexerParameterList", "OptionalLambdaSignature");
            int owner = list < 0 || Kind(list) != "ParameterList" ? SyntaxTree.NoNode : tree.Parent(list);
            return owner >= 0 && Kind(owner) is ("OperatorDeclaration" or "ConversionDeclaration" or "InstanceOperatorDeclaration" or "ExplicitInterfaceInstanceOperatorDeclaration" or
                "CheckedOperatorDeclaration" or "CheckedConversionDeclaration" or
                "ExplicitInterfaceOperatorDeclaration" or "ExplicitInterfaceCheckedOperatorDeclaration" or
                "ExplicitInterfaceConversionDeclaration" or "ExplicitInterfaceCheckedConversionDeclaration");
        }
        bool HasModifier(SyntaxList<ModifierNode> modifiers, string name)
        {
            foreach (var modifier in modifiers)
                if (modifier.Index >= 0 && tree.GetText(modifier.Index).SequenceEqual(name)) return true;
            return false;
        }
        bool Static(int node)
        {
            int member = Ancestor(node, "MemberDeclaration");
            return member >= 0 && tree.ChildCount(member) >= 3 &&
                HasModifier(MemberDeclarationNode.Create(tree, member).Modifiers, "static");
        }
        int ContainingType(int node) => Ancestor(node, "ClassDeclaration", "StructDeclaration",
            "InterfaceDeclaration", "RecordDeclaration", "UnionDeclaration");
        bool InStruct(int node)
        {
            int type = ContainingType(node);
            return type >= 0 && (Kind(type) is "StructDeclaration" or "UnionDeclaration" || IsRecordStruct(tree, type));
        }
        bool InExplicitlyReadonlyStruct(int node)
        {
            if (beforeCSharp72) return false;
            int type = ContainingType(node);
            // A readonly modifier on another partial declaration requires binding.
            return StructDeclarationNode.Is(tree, type) && tree.ChildCount(type) >= 2 &&
                HasModifier(StructDeclarationNode.Create(tree, type).Modifiers, "readonly");
        }
        ParseIssue ReadonlyStructFieldError(TextSpan span) =>
            new("CSN2095", "An instance field of a readonly struct must be readonly.", span, IssueCategory.Syntax);
        void CheckReadonlyStructFields(MemberDeclarationNode member, string bodyKind)
        {
            bool isField = bodyKind == "FieldDeclaration";
            if (HasModifier(member.Modifiers, "static") ||
                isField && HasModifier(member.Modifiers, "readonly") ||
                !InExplicitlyReadonlyStruct(member.Index))
                return;

            var declaration = isField
                ? FieldDeclarationNode.Create(tree, member.Body.Index).Value
                : EventFieldDeclarationNode.Create(tree, member.Body.Index).Variables;
            if (declaration.Index < 0 || tree.ChildCount(declaration.Index) < 2) return;

            foreach (var variable in declaration.Variables)
            {
                if (variable.Index < 0 || tree.ChildCount(variable.Index) == 0 || variable.Name.Index < 0)
                    continue;
                issues.Add(isField
                    ? ReadonlyStructFieldError(variable.Name.Span)
                    : new("CSN2097", "A readonly struct cannot declare an instance field-like event.",
                        variable.Name.Span, IssueCategory.Syntax));
            }
        }
        void TrackStructInitializer(int type, int initializer)
        {
            if (type >= 0 && (Kind(type) == "StructDeclaration" || IsRecordStruct(tree, type)))
                (structInitializers ??= new()).TryAdd(type, initializer);
        }
        bool HasPrimaryConstructor(int type)
        {
            if (type < 0 || tree.ChildCount(type) < 6) return false;
            if (ClassDeclarationNode.Is(tree, type))
                return ClassDeclarationNode.Create(tree, type).PrimaryConstructor.HasValue;
            return StructDeclarationNode.Is(tree, type) &&
                StructDeclarationNode.Create(tree, type).PrimaryConstructor.HasValue;
        }
        bool HasKeywordToken(int node, string keyword)
        {
            if (node < 0) return false;
            int count = tree.ChildCount(node);
            if (count == 0) return tree.GetText(node).SequenceEqual(keyword);
            for (int child = 0; child < count; child++)
                if (HasKeywordToken(tree.Child(node, child), keyword)) return true;
            return false;
        }
        bool HasParameters(int root)
        {
            var pending=new Stack<int>();pending.Push(root);
            while(pending.TryPop(out int node))
            {
                if (Kind(node) is "FixedParameter" or "ParameterArray" or "AnnotatedParameterArray" or
                    "NamedParamsParameter" or "ScopedParamsParameter") return true;
                for(int child=0;child<tree.ChildCount(node);child++){int c=tree.Child(node,child);if(c!=SyntaxTree.NoNode)pending.Push(c);}
            }
            return false;
        }
        void Error(int node,string message)=>issues.Add(DeclarationError(message,tree.Span(node)));
        void RequiresCSharp10(int node, string feature) =>
            issues.Add(new("CSN2011", $"{feature} requires C# 10.", tree.Span(node), IssueCategory.UnavailableFeature));

        SyntaxList<ModifierNode>? DeclarationModifiers(int node, string kind) => kind switch
        {
            "MemberDeclaration" => MemberDeclarationNode.Create(tree, node).Modifiers,
            "FixedBufferMember" => FixedBufferMemberClassMember.Create(tree, node).Modifiers,
            "ClassDeclaration" => ClassDeclarationNode.Create(tree, node).Modifiers,
            "RecordDeclaration" => RecordDeclarationNode.Create(tree, node).Modifiers,
            "UnionDeclaration" => UnionDeclarationNode.Create(tree, node).Modifiers,
            "StructDeclaration" => StructDeclarationNode.Create(tree, node).Modifiers,
            "InterfaceDeclaration" => InterfaceDeclarationNode.Create(tree, node).Modifiers,
            "EnumDeclaration" => EnumDeclarationNode.Create(tree, node).Modifiers,
            "NamedBaseEnumDeclaration" => NamedBaseEnumDeclarationNode.Create(tree, node).Modifiers,
            "DelegateDeclaration" => DelegateDeclarationNode.Create(tree, node).Modifiers,
            _ => null,
        };

        void CheckExtensionBlock(int node)
        {
            var block = ExtensionBlockNode.Create(tree, node);
            var receiver = block.Receiver;
            int owner = ContainingType(node);
            var container = ClassDeclarationNode.Is(tree, owner) ? ClassDeclarationNode.Create(tree, owner) : default;
            if (owner < 0 || !ClassDeclarationNode.Is(tree, owner) || container.TypeParameters.HasValue ||
                !HasModifier(container.Modifiers, "static") || ContainingType(owner) >= 0)
                Error(block.Keyword.Index, "An extension block requires a non-generic, non-nested static class.");

            if (!receiver.Name.HasValue && (receiver.Mode.HasValue || receiver.Scope.HasValue))
                Error(receiver.Index, "An unnamed extension receiver cannot have parameter modifiers.");
            if (CSharpSyntaxPolicy.IsDirectPointerType(tree, receiver.Type.Index))
                Error(receiver.Type.Index, "An extension receiver cannot have a pointer type.");
            if (receiver.Mode.HasValue && IsKnownReferenceType(receiver.Type.Index))
                Error(receiver.Type.Index, "A by-reference extension receiver requires a value type.");

            foreach (var member in block.Members)
            {
                int body = member.Body.Index;
                string kind = Kind(body);
                if (kind is "OperatorDeclaration" or "CheckedOperatorDeclaration" or "InstanceOperatorDeclaration")
                {
                    if (hasExtensionOperators)
                        CheckExtensionOperator(member, body, kind);
                    else
                        issues.Add(new("CSN2011", "Extension operators are unavailable in this composition.",
                            tree.Span(body), IssueCategory.UnsupportedCoverage));
                    continue;
                }

                bool indexer = kind is "IndexerDeclaration" or "ExpressionBodiedIndexer";
                if (indexer && version.Major < 15)
                {
                    issues.Add(CSharpSyntaxPolicy.UnavailableFeature("Extension indexers require C# 15.", tree.Span(body)));
                    continue;
                }

                if (!indexer && kind is not ("MethodDeclaration" or "PropertyDeclaration" or "ExpressionBodiedProperty"))
                {
                    Error(body, "This declaration cannot appear in an extension block.");
                    continue;
                }

                foreach (var modifier in member.Modifiers)
                {
                    var spelling = tree.GetText(modifier.Index);
                    if (spelling is "abstract" or "virtual" or "override" or "new" or "sealed" or
                        "partial" or "protected" or "readonly" or "required" or "volatile")
                        Error(modifier.Index, "This modifier cannot appear on an extension member.");
                    else if (indexer && spelling.SequenceEqual("static"))
                        Error(modifier.Index, "An extension indexer cannot be static.");
                }
                if (!receiver.Name.HasValue && (indexer || !HasModifier(member.Modifiers, "static")))
                    Error(body, "An instance extension member requires a named receiver.");
                if (CSharp11StaticInterfacePolicy.HasExplicitName(tree, body, kind))
                    Error(body, "An extension member cannot explicitly implement an interface member.");

                bool isExtern = HasModifier(member.Modifiers, "extern");
                if (indexer)
                {
                    if (kind == "ExpressionBodiedIndexer")
                        CheckBody(ExpressionBodiedIndexerMemberDeclarationExtension.Create(tree, body).Body.Index, isExtern, "indexer");
                    else
                    {
                        var declaration = IndexerDeclarationNode.Create(tree, body);
                        foreach (var accessor in declaration.Accessors)
                        {
                            CheckExtensionAccessor(accessor, isExtern, "indexer");
                            if (accessor.Modifiers.HasValue && HasKeywordToken(accessor.Modifiers.Value.Index, "protected"))
                                Error(accessor.Modifiers.Value.Index, "An extension indexer accessor cannot be protected.");
                            if (declaration.Ref.HasValue && tree.GetText(accessor.Keyword.Index).SequenceEqual("set"))
                                Error(accessor.Keyword.Index, "A ref-returning indexer cannot have a set accessor.");
                        }
                    }
                    continue;
                }

                var name = kind switch
                {
                    "MethodDeclaration" => MethodDeclarationNode.Create(tree, body).Name,
                    "PropertyDeclaration" => PropertyDeclarationNode.Create(tree, body).Name,
                    _ => ExpressionBodiedPropertyMemberDeclarationExtension.Create(tree, body).Name,
                };
                if (ClassDeclarationNode.Is(tree, owner) && name.Parts.Count == 1 &&
                    UnicodePolicy.TryNormalize(tree.GetText(name.Parts[0].Index).ToString(), version, true, out string memberName) &&
                    UnicodePolicy.TryNormalize(tree.GetText(container.Name.Index).ToString(), version, true, out string className) &&
                    memberName == className)
                    Error(name.Index, "An extension member cannot have the same name as its containing class.");

                if (kind == "MethodDeclaration")
                {
                    var method = MethodDeclarationNode.Create(tree, body);
                    CheckBody(method.Body.Index, isExtern, "method");
                    CheckMethodParameters(method.Parameters);
                }
                else if (kind == "PropertyDeclaration")
                {
                    var property = PropertyDeclarationNode.Create(tree, body);
                    if (property.Initializer.HasValue)
                        Error(property.Initializer.Value.Index, "An extension property cannot have an initializer.");
                    foreach (var accessor in property.Accessors)
                        CheckExtensionAccessor(accessor, isExtern, "property");
                }
                else if (isExtern)
                    Error(body, "An extern extension property cannot have a body.");
            }

            void CheckExtensionOperator(MemberDeclarationNode member, int node, string kind)
            {
                bool instance = kind == "InstanceOperatorDeclaration";
                var (token, parameters, body) = kind switch
                {
                    "InstanceOperatorDeclaration" => Components(InstanceOperatorDeclarationNode.Create(tree, node)),
                    "CheckedOperatorDeclaration" => ComponentsChecked(CheckedOperatorDeclarationNode.Create(tree, node)),
                    _ => ComponentsStatic(OperatorDeclarationNode.Create(tree, node)),
                };

                var modifiers = new HashSet<string>(StringComparer.Ordinal);
                foreach (var modifier in member.Modifiers)
                {
                    string spelling = Text(modifier.Index);
                    if (!modifiers.Add(spelling)) Error(modifier.Index, "An operator modifier can occur only once.");
                    if (spelling is not ("public" or "static" or "extern" or "unsafe"))
                        Error(modifier.Index, "This modifier cannot appear on an extension operator.");
                }
                if (!modifiers.Contains("public") || modifiers.Contains("static") == instance)
                    Error(node, instance ? "An instance extension operator must be public and non-static."
                        : "A static extension operator must be public and static.");
                if (instance && !receiver.Name.HasValue)
                    Error(node, "An instance extension operator requires a named receiver.");
                if (instance && TypeSyntaxTypeReference.Is(tree, receiver.Type.Index) &&
                    TypeSyntaxTypeReference.Create(tree, receiver.Type.Index) is var type &&
                    type.Ranks.Count == 0 && BuiltinTypeNameTypeBase.Is(tree, type.Element.Index) &&
                    !IsKnownReferenceType(receiver.Type.Index) &&
                    (!receiver.Mode.HasValue || Text(receiver.Mode.Value.Index) != "ref"))
                    Error(receiver.Index, "An instance extension operator on a value type requires a ref receiver.");

                int count = CountOperatorParameters(tree, parameters, CheckOperatorParameter);
                bool validArity = instance ? HasInstanceOperatorArity(count, token)
                    : HasStaticOperatorArity(count, token);
                if (!validArity && parameters.Index >= 0)
                    Error(parameters.Index, "This extension operator requires a fixed parameter list of the appropriate arity.");
                CheckBody(body, modifiers.Contains("extern"), "operator");
            }

            (string, ParameterListNode, int) Components(InstanceOperatorDeclarationNode op) =>
                (Text(op.Operator.Index), op.Parameters, op.Body.Index);
            (string, ParameterListNode, int) ComponentsChecked(CheckedOperatorDeclarationNode op) =>
                (Text(op.Operator.Index), op.Parameters, op.Body.Index);
            (string, ParameterListNode, int) ComponentsStatic(OperatorDeclarationNode op) =>
                (Text(op.Operator.Index), op.Parameters, op.Body.Index);

            bool IsKnownReferenceType(int index)
            {
                if (CSharp8NullablePolicy.IsAnnotatedArray(tree, index)) return true;
                if (!TypeSyntaxTypeReference.Is(tree, index)) return false;
                var type = TypeSyntaxTypeReference.Create(tree, index);
                return type.Ranks.Count > 0 || Text(type.Element.Index) is "string" or "object";
            }

            void CheckExtensionAccessor(AccessorNode accessor, bool isExtern, string declaration)
            {
                if (tree.GetText(accessor.Keyword.Index).SequenceEqual("init"))
                    Error(accessor.Keyword.Index, $"An extension {declaration} cannot declare an init accessor.");
                CheckBody(accessor.Body.Index, isExtern, declaration + " accessor");
            }

            void CheckBody(int index, bool isExtern, string declaration)
            {
                if (index < 0) return;
                bool bodyless = tree.GetText(index).SequenceEqual(";");
                if (bodyless && !isExtern)
                    Error(index, $"An extension {declaration} requires a body.");
                else if (!bodyless && isExtern)
                    Error(index, $"An extern extension {declaration} cannot have a body.");
            }

            void CheckMethodParameters(ParameterListNode parameterList)
            {
                if (parameterList.Index < 0) return;
                int end = parameterList.Span.End;
                for (int index = parameterList.Index + 1; index < tree.NodeCount && tree.Span(index).Start < end; index++)
                {
                    if (!FixedParameterNode.Is(tree, index)) continue;
                    var parameter = FixedParameterNode.Create(tree, index);
                    if (parameter.Receiver.HasValue || parameter.Mode.HasValue && Kind(parameter.Mode.Value.Index) is
                        ("InThisParameter" or "RefThisParameter" or "RefReadonlyThisParameter"))
                        Error(index, "An extension-block method cannot declare a this parameter.");
                }
            }
        }

        void CheckOrdinaryInstanceOperator(MemberDeclarationNode member, string kind)
        {
            int node = member.Body.Index;
            bool explicitInterface = kind == "ExplicitInterfaceInstanceOperatorDeclaration";
            var (token, parameters, body) = explicitInterface
                ? QualifiedParts(ExplicitInterfaceInstanceOperatorDeclarationNode.Create(tree, node))
                : InstanceParts(InstanceOperatorDeclarationNode.Create(tree, node));
            int owner = ContainingType(node);
            bool inInterface = owner >= 0 && Kind(owner) == "InterfaceDeclaration";
            bool inStruct = InStruct(node);
            var modifiers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var modifier in member.Modifiers)
            {
                string text = Text(modifier.Index);
                if (!modifiers.Add(text) && text != "readonly" && !inInterface)
                    Error(modifier.Index, "An operator modifier can occur only once.");
                if (text is not ("public" or "extern" or "unsafe" or "readonly" or "abstract" or
                    "virtual" or "override" or "sealed" or "new"))
                    Error(modifier.Index, "This modifier cannot appear on an instance operator.");
                else if (explicitInterface && text is not ("extern" or "unsafe" or "readonly") &&
                    !(inInterface && text is ("abstract" or "sealed")))
                    Error(modifier.Index, "This modifier cannot appear on an explicit instance operator implementation.");
            }

            if (!explicitInterface && (!inInterface && !modifiers.Contains("public") ||
                modifiers.Overlaps(["private", "protected", "internal"])))
                Error(node, "An instance operator must be public.");
            if (owner >= 0 && DeclarationModifiers(owner, Kind(owner)) is { } ownerModifiers)
            {
                if (HasModifier(ownerModifiers, "static"))
                    Error(node, "A static class cannot declare an instance operator.");
                if (!inInterface && modifiers.Contains("abstract") && !inStruct &&
                    !HasModifier(ownerModifiers, "abstract") && !HasModifier(ownerModifiers, "partial") &&
                    !HasModifier(ownerModifiers, "closed"))
                    Error(node, "An abstract instance operator requires an abstract class.");
            }
            if (inStruct && modifiers.Overlaps(["abstract", "virtual", "override", "sealed"]))
                Error(node, "A struct instance operator cannot be abstract, virtual, override or sealed.");
            if (!inInterface && modifiers.Contains("sealed") && !modifiers.Contains("override"))
                Error(node, "A sealed instance operator must also be an override.");

            int count = CountOperatorParameters(tree, parameters, CheckOperatorParameter);
            if (!HasInstanceOperatorArity(count, token) && parameters.Index >= 0)
                Error(parameters.Index, "This instance operator requires a fixed parameter list of the appropriate arity.");

            if (body >= 0 && !inInterface)
            {
                bool bodyless = Text(body) == ";";
                bool requiresBody = !modifiers.Contains("abstract") && !modifiers.Contains("extern");
                if (bodyless && requiresBody)
                    Error(body, "An instance operator requires a body.");
                else if (!bodyless && !requiresBody)
                    Error(body, "An abstract or extern instance operator cannot have a body.");
            }

            (string, ParameterListNode, int) InstanceParts(InstanceOperatorDeclarationNode op) =>
                (Text(op.Operator.Index), op.Parameters, op.Body.Index);
            (string, ParameterListNode, int) QualifiedParts(ExplicitInterfaceInstanceOperatorDeclarationNode op) =>
                (Text(op.Operator.Index), op.Parameters, op.Body.Index);
        }

        void CheckOperatorParameter(FixedParameterNode parameter)
        {
            if (parameter.Receiver.HasValue || parameter.Mode.HasValue &&
                Kind(parameter.Mode.Value.Index) is ("RefThisParameter" or "InThisParameter" or "RefReadonlyThisParameter"))
                Error(parameter.Index, "An operator cannot declare a this parameter.");
            if (parameter.Mode.HasValue && Text(parameter.Mode.Value.Index) is "ref" or "out")
                Error(parameter.Mode.Value.Index, "An operator parameter cannot be passed by ref or out.");
        }

        static bool HasInstanceOperatorArity(int count, string token) =>
            count == (token is "++" or "--" ? 0 : 1);

        void CheckBackingField(int node)
        {
            int property = Ancestor(node, "PropertyDeclaration", "ExpressionBodiedProperty");
            if (property < 0) return;
            if (Ancestor(property, "ExtensionBlock") >= 0)
                Error(node, "An extension property cannot use a backing field.");

            bool expression = Kind(property) == "ExpressionBodiedProperty";
            var refModifier = expression
                ? ExpressionBodiedPropertyMemberDeclarationExtension.Create(tree, property).Ref
                : PropertyDeclarationNode.Create(tree, property).Ref;
            if (refModifier.HasValue)
                Error(node, "A ref-returning property cannot use a backing field.");
            int owner = ContainingType(property);
            if (owner >= 0 && Kind(owner) == "InterfaceDeclaration" && !Static(property))
                Error(node, "An instance interface property cannot use a backing field.");
        }

        void CheckPropertyLocalName(int node, string kind)
        {
            int name = kind switch
            {
                "VariableDeclarator" => VariableDeclaratorNode.Create(tree, node).Name.Index,
                "ConstantDeclarator" => ConstantDeclaratorNode.Create(tree, node).Name.Index,
                "FixedDeclarator" => FixedDeclaratorNode.Create(tree, node).Name.Index,
                "LambdaSingleSignature" => LambdaSingleSignatureNode.Create(tree, node).Name.Index,
                "ModifiedImplicitLambdaParameter" => ModifiedImplicitLambdaParameterNode.Create(tree, node).Name.Index,
                "AttributedImplicitParameter" when Ancestor(node, "ModifiedImplicitLambdaSignature") >= 0 =>
                    AttributedImplicitParameterNode.Create(tree, node).Name.Index,
                "UsingDeclarator" => UsingDeclaratorNode.Create(tree, node).Name.Index,
                "LocalFunctionHeader" => LocalFunctionHeaderNode.Create(tree, node).Name.Index,
                "FixedParameter" => FixedParameterNode.Create(tree, node).Name.Index,
                "AnonymousParameter" => AnonymousParameterNode.Create(tree, node).Name.Index,
                "ForeachStatement" => ForeachStatementNode.Create(tree, node).Name.Index,
                "ReferenceForeach" => ReferenceForeachNode.Create(tree, node).Name.Index,
                "ScopedReferenceForeach" => ScopedReferenceForeachNode.Create(tree, node).Name.Index,
                "RefLocalDeclarator" => RefLocalDeclaratorNode.Create(tree, node).Name.Index,
                _ => SyntaxTree.NoNode,
            };
            if (name < 0 || !tree.GetText(name).SequenceEqual("field")) return;
            int owner = Ancestor(node, "Accessor", "ExpressionBodiedProperty");
            if (owner >= 0 && (Kind(owner) == "ExpressionBodiedProperty" ||
                Ancestor(owner, "PropertyDeclaration", "IndexerDeclaration") is int property &&
                property >= 0 && Kind(property) == "PropertyDeclaration"))
                Error(name, "A local declaration in a property body must escape the name field.");
        }

        int FindPartialMemberModifier(SyntaxList<ModifierNode> modifiers, string kind)
        {
            foreach (var modifier in modifiers)
                if (Kind(modifier.Index) == kind)
                    return modifier.Index;
            return SyntaxTree.NoNode;
        }

        void CheckPartialMemberOwner(int type, int modifier)
        {
            if (type < 0 || DeclarationModifiers(type, Kind(type)) is not { } modifiers || !HasModifier(modifiers, "partial"))
                Error(modifier, "A partial event or constructor requires a partial containing type.");
        }

        void CheckPartialEvent(MemberDeclarationNode member, string kind)
        {
            int partial = FindPartialMemberModifier(member.Modifiers, "PartialEventModifier");
            if (partial < 0) return;

            CheckPartialMemberOwner(ContainingType(member.Index), partial);
            if (HasModifier(member.Modifiers, "abstract"))
                Error(partial, "A partial event cannot be abstract.");
            int body = member.Body.Index;
            if (CSharp11StaticInterfacePolicy.HasExplicitName(tree, body, kind))
                Error(partial, "A partial event cannot explicitly implement an interface member.");

            if (kind == "EventFieldDeclaration")
            {
                foreach (var variable in EventFieldDeclarationNode.Create(tree, body).Variables.Variables)
                    if (variable.Initializer.HasValue)
                        Error(variable.Initializer.Value.Index, "A partial event cannot have an initializer.");
            }
            else if (kind != "ExplicitInterfaceEventDeclaration" && HasModifier(member.Modifiers, "extern"))
                Error(body, "An extern partial event cannot have accessor bodies.");
        }

        bool CheckPartialConstructor(ConstructorDeclarationNode constructor, int type)
        {
            int memberIndex = Ancestor(constructor.Index, "MemberDeclaration");
            if (memberIndex < 0 || tree.ChildCount(memberIndex) < 3) return false;
            var member = MemberDeclarationNode.Create(tree, memberIndex);
            int partial = FindPartialMemberModifier(member.Modifiers, "PartialConstructorModifier");
            if (partial < 0) return false;

            CheckPartialMemberOwner(type, partial);
            if (type >= 0)
            {
                int typeName = TypeName(type, Kind(type));
                if (typeName >= 0 &&
                    UnicodePolicy.TryNormalize(Text(typeName), version, true, out string declaredName) &&
                    UnicodePolicy.TryNormalize(Text(constructor.Name.Index), version, true, out string constructorName) &&
                    !StringComparer.Ordinal.Equals(declaredName, constructorName))
                    Error(constructor.Name.Index, "A partial constructor must use the containing type's name.");
            }

            foreach (var modifier in member.Modifiers)
                if (Text(modifier.Index) is not ("partial" or "public" or "private" or "protected" or "internal" or "unsafe" or "extern"))
                    Error(modifier.Index, "This modifier cannot appear on a partial instance constructor.");

            bool isExtern = HasModifier(member.Modifiers, "extern");
            bool hasBody = constructor.Body.Index >= 0 && Text(constructor.Body.Index) != ";";
            if (isExtern && hasBody)
                Error(constructor.Body.Index, "An extern partial constructor cannot have a body.");

            bool defining = constructor.Body.Index >= 0 && !hasBody && !isExtern;
            if (defining && constructor.Initializer.HasValue)
                Error(constructor.Initializer.Value.Index, "A defining partial constructor cannot have a constructor initializer.");
            return defining;
        }

        void CheckPartialProperty(MemberDeclarationNode member, string kind)
        {
            int partial = FindPartialPropertyModifier(tree, member.Modifiers);
            if (partial < 0) return;

            int owner = ContainingType(member.Index);
            if (owner < 0 || DeclarationModifiers(owner, Kind(owner)) is not { } modifiers ||
                !HasModifier(modifiers, "partial"))
                Error(partial, "A partial property or indexer requires a partial containing type.");

            int body = member.Body.Index;
            if (HasModifier(member.Modifiers, "abstract"))
                Error(partial, "A partial property or indexer cannot be abstract.");
            if (CSharp11StaticInterfacePolicy.HasExplicitName(tree, body, kind))
                Error(partial, "A partial property or indexer cannot explicitly implement an interface member.");

            bool indexer = kind is "IndexerDeclaration" or "ExpressionBodiedIndexer";
            if (indexer && HasModifier(member.Modifiers, "static"))
                Error(partial, "An indexer cannot be static.");

            bool isExtern = HasModifier(member.Modifiers, "extern");
            if (kind is "ExpressionBodiedProperty" or "ExpressionBodiedIndexer")
            {
                if (isExtern) Error(body, "An extern partial property or indexer cannot have a body.");
                return;
            }

            var accessors = kind == "PropertyDeclaration"
                ? PropertyDeclarationNode.Create(tree, body).Accessors
                : IndexerDeclarationNode.Create(tree, body).Accessors;
            int bodyless = SyntaxTree.NoNode;
            bool hasBody = false;
            foreach (var accessor in accessors)
            {
                if (Text(accessor.Body.Index) == ";") bodyless = accessor.Keyword.Index;
                else hasBody = true;
            }

            if (isExtern && hasBody)
                Error(body, "An extern partial property or indexer cannot have a body.");
            if (hasBody && bodyless >= 0 && (indexer || version.Major < 14))
                Error(bodyless, "An implementing partial property or indexer requires accessor bodies.");
            if (!indexer && PropertyDeclarationNode.Create(tree, body).Initializer is { HasValue: true } initializer &&
                (!hasBody || isExtern || version.Major < 14 ||
                    hasFieldKeyword && !HasBackingStorage(tree, PropertyDeclarationNode.Create(tree, body))))
                Error(initializer.Value.Index, "This partial property cannot have an initializer.");
        }

        void CheckCheckedOperator(int node, bool conversion)
        {
            var (parameters, body, token) = conversion
                ? (CheckedConversionDeclarationNode.Create(tree, node).Parameters, CheckedConversionDeclarationNode.Create(tree, node).Body, "explicit")
                : (CheckedOperatorDeclarationNode.Create(tree, node).Parameters, CheckedOperatorDeclarationNode.Create(tree, node).Body,
                    Text(CheckedOperatorDeclarationNode.Create(tree, node).Operator.Index));

            int count = CountOperatorParameters(tree, parameters, parameter =>
            {
                if (parameter.Mode.HasValue && Text(parameter.Mode.Value.Index) is "ref" or "out")
                    Error(parameter.Mode.Value.Index, "An operator parameter cannot be passed by ref or out.");
            });
            bool validCount = token switch
            {
                "explicit" or "++" or "--" => count == 1,
                "-" => count is 1 or 2,
                _ => count == 2,
            };
            if (!validCount && parameters.Index >= 0)
                Error(parameters.Index, "This checked operator requires a fixed parameter list of the appropriate arity.");

            int member = Ancestor(node, "MemberDeclaration");
            int type = ContainingType(node);
            if (member < 0 || type < 0 || Kind(type) == "InterfaceDeclaration" || tree.ChildCount(member) < 3)
                return;
            var modifiers = MemberDeclarationNode.Create(tree, member).Modifiers;
            if (!HasModifier(modifiers, "public") || !HasModifier(modifiers, "static"))
                Error(node, "A checked operator or conversion must be public and static.");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var modifier in modifiers)
            {
                string name = Text(modifier.Index);
                if (!seen.Add(name)) Error(modifier.Index, "An operator modifier can occur only once.");
                if (name is not ("public" or "static" or "extern" or "unsafe"))
                    Error(modifier.Index, "This modifier is unavailable on a checked operator or conversion.");
            }
            if (body.Index < 0) return;
            bool hasBody = !tree.GetText(body.Index).SequenceEqual(";");
            if (seen.Contains("extern") && hasBody)
                Error(body.Index, "An extern checked operator or conversion cannot have an implementation body.");
            else if (!seen.Contains("extern") && !hasBody)
                Error(body.Index, "A checked operator or conversion requires an implementation body or extern.");
        }

        void CheckClosedModifiers(int node, string kind, SyntaxList<ModifierNode> modifiers)
        {
            int closed = SyntaxTree.NoNode;
            foreach (var modifier in modifiers)
            {
                if (!ClosedModifierModifier.Is(tree, modifier.Index)) continue;
                if (closed == SyntaxTree.NoNode) closed = modifier.Index;
                else if (kind != "RecordDeclaration") Error(modifier.Index, "The closed modifier can occur only once.");
            }

            if (closed == SyntaxTree.NoNode) return;
            if (version.Major < 15)
            {
                issues.Add(CSharpSyntaxPolicy.UnavailableFeature("Closed hierarchies require C# 15.", tree.Span(closed)));
                return;
            }
            if (kind != "ClassDeclaration" && (kind != "RecordDeclaration" || IsRecordStruct(tree, node)))
            {
                Error(closed, "The closed modifier is allowed only on class and record class declarations.");
                return;
            }

            foreach (var modifier in modifiers)
            {
                if (Text(modifier.Index) == "abstract")
                    Error(modifier.Index, "A closed class is implicitly abstract and cannot specify abstract.");
                else if (Text(modifier.Index) is "sealed" or "static")
                    Error(modifier.Index, "A closed class cannot be sealed or static.");
            }
        }

        void CheckFileLocalModifiers(int node, string kind, SyntaxList<ModifierNode> modifiers)
        {
            int file = SyntaxTree.NoNode;
            int accessibility = SyntaxTree.NoNode;
            foreach (var modifier in modifiers)
            {
                if (modifier.Index < 0) continue;
                if (FileModifierModifier.Is(tree, modifier.Index))
                {
                    if (file < 0) file = modifier.Index;
                    else if (kind != "RecordDeclaration") Error(modifier.Index, "The file modifier can occur only once.");
                }
                else if (Text(modifier.Index) is "public" or "internal" or "protected" or "private")
                    accessibility = modifier.Index;
            }
            if (file < 0) return;
            if (version.Major < 11)
                issues.Add(new("CSN2011", "File-local types require C# 11.", tree.Span(file), IssueCategory.UnavailableFeature));
            else if (kind is "MemberDeclaration" or "FixedBufferMember" || ContainingType(node) >= 0)
                Error(file, "The file modifier is allowed only on namespace-level type declarations.");
            else if (accessibility >= 0)
                Error(accessibility, "A file-local type cannot declare an accessibility modifier.");
        }

        void CheckRefField(RefFieldDeclarationNode field)
        {
            if (version.Major < 11)
            {
                issues.Add(new("CSN2011", "Ref fields require C# 11.", field.Span, IssueCategory.UnavailableFeature));
                return;
            }

            int owner = ContainingType(field.Index);
            if (owner < 0 || !StructDeclarationNode.Is(tree, owner))
            {
                Error(field.Index, "A ref field must be declared in a ref struct.");
                return;
            }

            var ownerModifiers = StructDeclarationNode.Create(tree, owner).Modifiers;
            bool refStruct = false;
            foreach (var modifier in ownerModifiers)
                refStruct |= RefStructModifierModifier.Is(tree, modifier.Index);
            // Another part may declare the struct ref, including in a different file.
            if (!refStruct && !HasModifier(ownerModifiers, "partial"))
                Error(field.Index, "A ref field must be declared in a ref struct.");

            int member = Ancestor(field.Index, "MemberDeclaration");
            if (member >= 0 && tree.ChildCount(member) >= 3)
            {
                var modifiers = MemberDeclarationNode.Create(tree, member).Modifiers;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                int accessCount = 0;
                foreach (var modifier in modifiers)
                {
                    string name = Text(modifier.Index);
                    if (name != "required" && !seen.Add(name))
                        Error(modifier.Index, "A ref field modifier can occur only once.");
                    if (name is not ("public" or "internal" or "private" or "new" or "unsafe" or "readonly" or "required"))
                        Error(modifier.Index, "This modifier is unavailable on a ref field.");
                    if (name is "public" or "internal" or "private")
                        if (++accessCount > 1)
                            Error(modifier.Index, "A ref field can declare only one accessibility modifier.");
                }
                if (HasModifier(ownerModifiers, "readonly") && !seen.Contains("readonly"))
                    Error(field.Index, "A ref field in a readonly ref struct must declare readonly before ref.");
            }

            foreach (var variable in field.Variables)
                if (variable.Initializer.HasValue)
                {
                    TrackStructInitializer(owner, variable.Initializer.Value.Index);
                    break;
                }
        }

        void CheckRequiredModifiers(int node, string kind, SyntaxList<ModifierNode> modifiers)
        {
            int required = SyntaxTree.NoNode;
            foreach (var modifier in modifiers)
            {
                if (!RequiredModifierModifier.Is(tree, modifier.Index)) continue;
                if (required >= 0) Error(modifier.Index, "The required modifier can occur only once.");
                else required = modifier.Index;
            }
            if (required < 0) return;
            if (version.Major < 11)
            {
                issues.Add(new("CSN2011", "Required members require C# 11.", tree.Span(required), IssueCategory.UnavailableFeature));
                return;
            }

            int owner = ContainingType(node);
            if (kind != "MemberDeclaration" || owner < 0 || Kind(owner) == "InterfaceDeclaration")
            {
                Error(required, "The required modifier is allowed on instance fields and properties of classes, structs and records.");
                return;
            }

            int body = MemberDeclarationNode.Create(tree, node).Body.Index;
            if (body < 0) return;
            string bodyKind = Kind(body);
            if (HasModifier(modifiers, "static") || bodyKind is not ("FieldDeclaration" or "RefFieldDeclaration" or "PropertyDeclaration" or "ExpressionBodiedProperty"))
            {
                Error(required, "The required modifier is allowed only on instance fields and properties.");
                return;
            }

            bool readonlyStruct = false;
            if (DeclarationModifiers(owner, Kind(owner)) is { } ownerModifiers)
            {
                if (HasModifier(ownerModifiers, "static"))
                {
                    Error(required, "A static type cannot declare a required member.");
                    return;
                }
                readonlyStruct = (Kind(owner) == "StructDeclaration" || IsRecordStruct(tree, owner)) &&
                    HasModifier(ownerModifiers, "readonly");
            }

            if (bodyKind is "FieldDeclaration" or "RefFieldDeclaration")
            {
                if (readonlyStruct)
                    Error(required, "A readonly struct cannot declare a required field.");
                foreach (var modifier in modifiers)
                {
                    string name = Text(modifier.Index);
                    if (name == "readonly")
                        Error(modifier.Index, "A required field cannot be readonly.");
                    else if (name is not ("required" or "new" or "public" or "internal" or "protected" or "private" or "unsafe" or "volatile"))
                        Error(modifier.Index, "This modifier is unavailable on a required field.");
                }
                return;
            }

            if (bodyKind == "PropertyDeclaration")
            {
                var property = PropertyDeclarationNode.Create(tree, body);
                if (property.NamePrefix.HasValue || property.NameExtension.HasValue || property.Name.Parts.Count > 1)
                {
                    Error(required, "An explicit interface property cannot be required.");
                    return;
                }
                bool hasSetter = false;
                bool hasSet = false;
                bool automatic = !HasModifier(modifiers, "extern") && !HasModifier(modifiers, "partial");
                foreach (var accessor in property.Accessors)
                {
                    string keyword = Text(accessor.Keyword.Index);
                    hasSetter |= keyword is "set" or "init";
                    hasSet |= keyword == "set";
                    automatic &= Text(accessor.Body.Index) == ";";
                }
                if (!property.Ref.HasValue && hasSetter)
                {
                    if (readonlyStruct && automatic && hasSet)
                        Error(required, "A required auto-property in a readonly struct cannot have a set accessor.");
                    return;
                }
            }
            Error(required, "A required property must have a set or init accessor.");
        }

        int TypeName(int node, string kind) => kind switch
        {
            "ClassDeclaration" => ClassDeclarationNode.Create(tree, node).Name.Index,
            "StructDeclaration" => StructDeclarationNode.Create(tree, node).Name.Index,
            "InterfaceDeclaration" => InterfaceDeclarationNode.Create(tree, node).Name.Index,
            "EnumDeclaration" => EnumDeclarationNode.Create(tree, node).Name.Index,
            "NamedBaseEnumDeclaration" => NamedBaseEnumDeclarationNode.Create(tree, node).Name.Index,
            "DelegateDeclaration" => DelegateDeclarationNode.Create(tree, node).Name.Index,
            "RecordDeclaration" => RecordDeclarationNode.Create(tree, node).Name.Index,
            "UnionDeclaration" => UnionDeclarationNode.Create(tree, node).Name.Index,
            "TypeParameter" => TypeParameterNode.Create(tree, node).Name.Index,
            _ => SyntaxTree.NoNode
        };

        void RequirePrivateProtectedVersion(SyntaxList<ModifierNode> modifiers)
        {
            int privateModifier = -1;
            int protectedModifier = -1;
            foreach (var modifier in modifiers)
            {
                var text = tree.GetText(modifier.Index);
                if (text.SequenceEqual("private"))
                {
                    if (privateModifier >= 0) return;
                    privateModifier = modifier.Index;
                }
                else if (text.SequenceEqual("protected"))
                {
                    if (protectedModifier >= 0) return;
                    protectedModifier = modifier.Index;
                }
                else if (text.SequenceEqual("public") || text.SequenceEqual("internal"))
                    return;
            }
            if (privateModifier >= 0 && protectedModifier >= 0)
                issues.Add(new("CSN2011", "Private protected accessibility requires C# 7.2.",
                    tree.Span(Math.Max(privateModifier, protectedModifier)), IssueCategory.UnavailableFeature));
        }

        void CheckReadonlyDeclaration(int node, string kind)
        {
            if (DeclarationModifiers(node, kind) is not { } modifiers) return;
            int keyword = SyntaxTree.NoNode;
            bool isStatic = false;
            bool isProtected = false;
            foreach (var modifier in modifiers)
            {
                var text = tree.GetText(modifier.Index);
                isStatic |= text.SequenceEqual("static");
                isProtected |= text.SequenceEqual("protected");
                if (!text.SequenceEqual("readonly")) continue;
                if (keyword >= 0) Error(modifier.Index, "The readonly modifier can occur only once.");
                else keyword = modifier.Index;
            }
            if (keyword < 0) return;
            if (kind != "MemberDeclaration")
            {
                Error(keyword, "The readonly modifier is permitted on fields, structs and eligible struct instance members.");
                return;
            }
            int body = MemberDeclarationNode.Create(tree, node).Body.Index;
            if (body < 0) return;
            string bodyKind = Kind(body);
            if (bodyKind is "FieldDeclaration" or "RefFieldDeclaration") return;
            if (isStatic || !InStruct(node) || bodyKind is not ("MethodDeclaration" or
                "PropertyDeclaration" or "IndexerDeclaration" or "ExpressionBodiedProperty" or
                "ExpressionBodiedIndexer" or "EventPropertyDeclaration" or "ExpressionBodiedEventProperty" or
                "InstanceOperatorDeclaration" or "ExplicitInterfaceInstanceOperatorDeclaration"))
                Error(keyword, "The readonly member modifier requires an instance method, property, indexer or custom event in a struct.");
            else if (isProtected)
                Error(keyword, "A readonly struct member cannot declare protected accessibility.");
            else if (version.Major < 8)
                issues.Add(new("CSN2011", "Readonly instance members require C# 8.",
                    tree.Span(keyword), IssueCategory.UnavailableFeature));
        }

        void CheckSealedRecordToString(MemberDeclarationNode member)
        {
            int methodIndex = member.Body.Index;
            if (!MethodDeclarationNode.Is(tree, methodIndex) || tree.ChildCount(methodIndex) < 9 ||
                !HasModifier(member.Modifiers, "sealed") || !HasModifier(member.Modifiers, "override"))
                return;
            int owner = ContainingType(member.Index);
            if (!RecordDeclarationNode.Is(tree, owner) || tree.ChildCount(owner) < 10) return;

            var record = RecordDeclarationNode.Create(tree, owner);
            // Another part may seal the record, including in a different file.
            if (HasModifier(record.Modifiers, "sealed") || HasModifier(record.Modifiers, "partial")) return;

            var method = MethodDeclarationNode.Create(tree, methodIndex);
            if (method.NamePrefix.HasValue || method.NameExtension.HasValue || method.TypeParameters.HasValue ||
                method.Name.Index < 0 || tree.ChildCount(method.Name.Index) == 0 || method.Name.Parts.Count != 1 ||
                method.Parameters.Index < 0 || HasParameters(method.Parameters.Index))
                return;

            int name = method.Name.Parts[0].Index;
            if (UnicodePolicy.TryNormalize(Text(name), version, true, out string identifier) && identifier == "ToString")
                RequiresCSharp10(name, "A sealed ToString override in an unsealed record");
        }

        void CheckUnionDeclaration(UnionDeclarationNode union)
        {
            if (version.Major < 15)
            {
                issues.Add(CSharpSyntaxPolicy.UnavailableFeature("Union declarations require C# 15.", union.Keyword.Span));
                return;
            }

            var modifiers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var modifier in union.Modifiers)
            {
                string name = Text(modifier.Index);
                if (!modifiers.Add(name))
                    Error(modifier.Index, "A union modifier can occur only once.");
                if (name is not ("new" or "public" or "private" or "protected" or "internal" or
                    "unsafe" or "readonly" or "partial" or "file"))
                    Error(modifier.Index, "This modifier is unavailable on a union declaration.");
            }

            int accessCount = modifiers.Count(name => name is "public" or "private" or "protected" or "internal");
            if (accessCount > 1 && !(accessCount == 2 && modifiers.Contains("protected") &&
                (modifiers.Contains("private") || modifiers.Contains("internal"))))
                Error(union.Name.Index, "These union accessibility modifiers cannot be combined.");
            if (ContainingType(union.Index) < 0 && modifiers.Overlaps(["new", "private", "protected"]))
                Error(union.Name.Index, "A namespace-level union cannot declare new, private or protected.");
            if (!union.Cases.HasValue && !modifiers.Contains("partial"))
                Error(union.Name.Index, "A union declaration requires at least one case type.");

            int bracedBody = union.Body.Index;
            if (!BracedUnionBodyNode.Is(tree, bracedBody)) return;
            foreach (var item in BracedUnionBodyNode.Create(tree, bracedBody).Members)
            {
                if (FixedBufferMemberClassMember.Is(tree, item.Index))
                {
                    Error(item.Index, "A union cannot declare an instance field.");
                    continue;
                }
                if (!MemberDeclarationNode.Is(tree, item.Index)) continue;
                var member = MemberDeclarationNode.Create(tree, item.Index);
                if (HasModifier(member.Modifiers, "static")) continue;
                int body = member.Body.Index;
                string kind = Kind(body);
                bool storage = kind switch
                {
                    "FieldDeclaration" or "RefFieldDeclaration" => true,
                    "EventFieldDeclaration" => FindPartialMemberModifier(member.Modifiers, "PartialEventModifier") < 0,
                    "PropertyDeclaration" => HasUnionPropertyStorage(member, PropertyDeclarationNode.Create(tree, body)),
                    "ExpressionBodiedProperty" => UsesBackingField(tree, body),
                    _ => false,
                };
                if (storage)
                    Error(body, "A union cannot declare an instance field, auto-property or field-like event.");
            }
        }

        bool HasUnionPropertyStorage(MemberDeclarationNode member, PropertyDeclarationNode property)
        {
            if (FindPartialPropertyModifier(tree, member.Modifiers) < 0)
                return HasBackingStorage(tree, property);

            foreach (var accessor in property.Accessors)
                if (Text(accessor.Body.Index) != ";")
                    return HasBackingStorage(tree, property);
            return false; // A definition has no accessor implementation.
        }

        void CheckRecordDeclaration(RecordDeclarationNode record)
        {
            bool isStruct = IsRecordStruct(tree, record.Index);
            var modifiers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var modifier in record.Modifiers)
            {
                string name = Text(modifier.Index);
                if (!modifiers.Add(name))
                    Error(modifier.Index, "A record modifier can occur only once.");
                bool allowed = name is "new" or "public" or "private" or "protected" or "internal" or "unsafe" or "partial" or "file" or "closed" ||
                    (isStruct ? name == "readonly" : name is "abstract" or "sealed");
                if (!allowed)
                    Error(modifier.Index, "This modifier is unavailable on a record declaration.");
            }

            int accessCount = modifiers.Count(name => name is "public" or "private" or "protected" or "internal");
            if (accessCount > 1 && !(accessCount == 2 && modifiers.Contains("protected") &&
                (modifiers.Contains("private") || modifiers.Contains("internal"))))
                Error(record.Index, "These record accessibility modifiers cannot be combined.");
            if (modifiers.Overlaps(["new", "private", "protected"]) &&
                Ancestor(record.Index, "ClassDeclaration", "StructDeclaration", "InterfaceDeclaration", "RecordDeclaration") < 0)
                Error(record.Index, "A namespace-level record cannot declare new, private or protected.");

            if (!isStruct && modifiers.Contains("abstract") && modifiers.Contains("sealed"))
                Error(record.Index, "A record cannot be both abstract and sealed.");
            if (record.Base.HasValue && record.Base.Value.Arguments.HasValue)
            {
                if (isStruct)
                    Error(record.Base.Value.Arguments.Value.Index, "A record struct cannot pass arguments to an interface.");
                else if (!record.Parameters.HasValue)
                    Error(record.Base.Value.Index, "Record base arguments require a positional parameter list.");
            }
            if (!record.Parameters.HasValue) return;

            var parameters = record.Parameters.Value;
            int end = tree.Span(parameters.Index).End;
            for (int n = parameters.Index + 1; n < tree.NodeCount && tree.Span(n).Start < end; n++)
            {
                if (!FixedParameterNode.Is(tree, n)) continue;
                var parameter = FixedParameterNode.Create(tree, n);
                if (parameter.Receiver.HasValue || parameter.Mode.HasValue &&
                    (Text(parameter.Mode.Value.Index) is "ref" or "out" ||
                     Kind(parameter.Mode.Value.Index) is "InThisParameter" or "RefThisParameter"))
                    Error(n, "A record positional parameter cannot use ref, out or this.");
            }
        }

        for(int node=0;node<tree.NodeCount;node++)
        {
            string kind=Kind(node);
            if (kind == "ExtensionBlock")
                CheckExtensionBlock(node);
            if (hasFieldKeyword)
            {
                if (kind == "BackingFieldExpression") CheckBackingField(node);
                else CheckPropertyLocalName(node, kind);
            }
            if (hasImplicitLambdaModifiers && kind == "LambdaImplicitSignature")
            {
                foreach (var parameter in LambdaImplicitSignatureNode.Create(tree, node).Items)
                    if (Text(parameter.Index) == "scoped")
                        Error(parameter.Index, "Escape scoped when using it as an unmodified parenthesized lambda parameter.");
            }
            if (hasImplicitLambdaModifiers && kind == "AttributedImplicitParameter")
            {
                int name = AttributedImplicitParameterNode.Create(tree, node).Name.Index;
                if (Text(name) == "scoped")
                    Error(name, "Escape scoped when using it as an unmodified parenthesized lambda parameter.");
            }
            if ((hasFileLocalTypes || hasRequiredMembers || hasScopedDeclarations || hasExtensionMembers || hasClosedHierarchies) && tree.ChildCount(node) >= 3)
            {
                if (DeclarationModifiers(node, kind) is { } modifiers)
                {
                    if (hasFileLocalTypes) CheckFileLocalModifiers(node, kind, modifiers);
                    if (hasRequiredMembers) CheckRequiredModifiers(node, kind, modifiers);
                    if (hasClosedHierarchies) CheckClosedModifiers(node, kind, modifiers);
                }
                if (version.Major >= 11)
                {
                    int typeName = TypeName(node, kind);
                    if (typeName >= 0)
                    {
                        var name = tree.GetText(typeName);
                        if (hasFileLocalTypes && name.SequenceEqual("file"))
                            Error(typeName, "A type or type parameter cannot be named file unless the identifier is escaped.");
                        if (hasRequiredMembers && name.SequenceEqual("required"))
                            Error(typeName, "A type or type parameter cannot be named required unless the identifier is escaped.");
                        if (hasScopedDeclarations && name.SequenceEqual("scoped"))
                            Error(typeName, "A type or type parameter cannot be named scoped unless the identifier is escaped.");
                        if (hasExtensionMembers && name.SequenceEqual("extension"))
                            Error(typeName, "A type or type parameter cannot be named extension unless the identifier is escaped.");
                        if (version.Major >= 15 && hasClosedHierarchies && name.SequenceEqual("closed"))
                            Error(typeName, "A type or type parameter cannot be named closed unless the identifier is escaped.");
                    }
                }
            }
            if (kind == "RefFieldDeclaration" && tree.ChildCount(node) >= 4)
                CheckRefField(RefFieldDeclarationNode.Create(tree, node));
            if (kind == "MemberDeclaration" && tree.ChildCount(node) >= 3)
            {
                var member = MemberDeclarationNode.Create(tree, node);
                if (member.Body.Index >= 0)
                {
                    string bodyKind = Kind(member.Body.Index);
                    if (bodyKind is "FieldDeclaration" or "EventFieldDeclaration")
                        CheckReadonlyStructFields(member, bodyKind);
                    if (bodyKind is "PropertyDeclaration" or "IndexerDeclaration" or "ExpressionBodiedProperty" or "ExpressionBodiedIndexer")
                        CheckPartialProperty(member, bodyKind);
                    if (bodyKind is "EventFieldDeclaration" or "EventPropertyDeclaration" or "ExpressionBodiedEventProperty" or "ExplicitInterfaceEventDeclaration")
                        CheckPartialEvent(member, bodyKind);
                    if (bodyKind is ("InstanceOperatorDeclaration" or "ExplicitInterfaceInstanceOperatorDeclaration") &&
                        Ancestor(member.Index, "ExtensionBlock") < 0)
                        CheckOrdinaryInstanceOperator(member, bodyKind);
                    bool qualifiedOperator = CSharp11StaticInterfacePolicy.IsQualifiedOperator(bodyKind);
                    bool qualifiedEvent = bodyKind == "ExplicitInterfaceEventDeclaration";
                    if (qualifiedOperator || qualifiedEvent || HasModifier(member.Modifiers, "static") &&
                        CSharp11StaticInterfacePolicy.HasExplicitName(tree, member.Body.Index, bodyKind))
                    {
                        int owner = ContainingType(node);
                        if (owner >= 0 && Kind(owner) != "InterfaceDeclaration")
                        {
                            if (qualifiedEvent)
                                Error(member.Body.Index, "An explicit interface event implementation requires add and remove accessors.");
                            else
                                CSharp11StaticInterfacePolicy.CheckClassImplementation(tree, member, bodyKind,
                                    qualifiedOperator, allowsStaticInterfaceMembers, Error);
                        }
                    }
                }
            }
            if (kind is ("CheckedOperatorDeclaration" or "CheckedConversionDeclaration") && tree.ChildCount(node) >= 6 &&
                !(hasExtensionOperators && kind == "CheckedOperatorDeclaration" && Ancestor(node, "ExtensionBlock") >= 0))
                CheckCheckedOperator(node, kind == "CheckedConversionDeclaration");
            if (UnionDeclarationNode.Is(tree, node) && tree.ChildCount(node) >= 9)
                CheckUnionDeclaration(UnionDeclarationNode.Create(tree, node));
            if (kind == "RecordDeclaration" && tree.ChildCount(node) >= 10)
                CheckRecordDeclaration(RecordDeclarationNode.Create(tree, node));
            if (version.Major == 9 && kind == "MemberDeclaration" && tree.ChildCount(node) >= 3)
                CheckSealedRecordToString(MemberDeclarationNode.Create(tree, node));
            if (beforeCSharp72 && tree.ChildCount(node) >= 2 &&
                DeclarationModifiers(node, kind) is { Count: >= 2 } declarationModifiers &&
                (kind is "MemberDeclaration" or "FixedBufferMember" ||
                    Ancestor(node, "ClassDeclaration", "StructDeclaration", "InterfaceDeclaration") >= 0))
                RequirePrivateProtectedVersion(declarationModifiers);
            if (tree.ChildCount(node) >= 3 && kind is ("MemberDeclaration" or "FixedBufferMember" or
                "ClassDeclaration" or "InterfaceDeclaration" or "EnumDeclaration" or "NamedBaseEnumDeclaration" or "DelegateDeclaration"))
                CheckReadonlyDeclaration(node, kind);
            if (version.Major >= 10 && tree.ChildCount(node) >= 2 &&
                DeclarationModifiers(node, kind) is { Count: > 0 } recordMemberModifiers &&
                IsRecordStruct(tree, ContainingType(node)))
                foreach (var modifier in recordMemberModifiers)
                {
                    string name = Text(modifier.Index);
                    if (name == "protected" || (kind == "MemberDeclaration" && name is ("abstract" or "virtual" or "sealed")))
                        Error(modifier.Index, "This modifier is unavailable on a record struct member.");
                }
            if (kind is "ExtendedInterfaceMember" or "InterfaceNestedType")
            {
                if (version.Major < 8)
                    issues.Add(new("CSN2011", "Extended interface member declarations require C# 8.",
                        tree.Span(node), IssueCategory.UnavailableFeature));
                else
                    CSharp8InterfacePolicy.Check(tree, node, version, allowsStaticInterfaceMembers, Error);
            }
            if (kind == "ClassDeclaration" && HasPrimaryConstructor(node))
            {
                var declaration = ClassDeclarationNode.Create(tree, node);
                if (HasModifier(declaration.Modifiers, "static"))
                    Error(declaration.PrimaryConstructor.Value.Index, "A static class cannot declare a primary constructor.");
            }
            if (kind == "StructDeclaration" && tree.ChildCount(node) >= 2 && version.Major < 13)
            {
                var declaration = StructDeclarationNode.Create(tree, node);
                foreach (var modifier in declaration.Modifiers)
                {
                    if (beforeCSharp72 && tree.GetText(modifier.Index).SequenceEqual("readonly"))
                        issues.Add(new("CSN2011", "Readonly struct declarations require C# 7.2.",
                            modifier.Span, IssueCategory.UnavailableFeature));
                    if (declaration.Bases.HasValue && RefStructModifierModifier.Is(tree, modifier.Index))
                        issues.Add(new("CSN2011", "An interface list on a ref struct requires C# 13.",
                            declaration.Bases.Value.Span, IssueCategory.UnavailableFeature));
                }
            }
            if (kind == "UsingDeclaration")
            {
                int owner = Ancestor(node, "SwitchSection", "Block", "LabeledStatement");
                if (owner >= 0 && Kind(owner) == "SwitchSection")
                    Error(node, "A using declaration cannot appear directly in a switch section. Use a block.");
            }
            if(kind=="FixedBufferMember")
            {
                if (IsRecordStruct(tree, ContainingType(node)))
                    Error(node, "A record struct cannot declare a fixed buffer.");
                else if(!InStruct(node))Error(node,"A fixed buffer declaration requires a struct owner.");
                var buffer=SyntaxView.Cast<FixedBufferMemberClassMember>(tree,node);
                if (InExplicitlyReadonlyStruct(node) && !HasModifier(buffer.Modifiers, "static"))
                    foreach (var variable in buffer.Variables)
                        if (variable.Index >= 0 && tree.ChildCount(variable.Index) > 0 && variable.Name.Index >= 0)
                            issues.Add(ReadonlyStructFieldError(variable.Name.Span));
                // CSharp3 spells buffer-element-type as type. A named type can
                // denote a permitted primitive through an alias; binding is deferred.
                bool deferredName=version.Major>=3 && SyntaxView.TryCast<TypeSyntaxTypeReference>(tree,buffer.Type.Index,out var element)
                    && element.Ranks.Count==0 && Kind(element.Element.Index) is "NamedTypeName" or "AliasQualifiedTypeName" or "GenericTypeName";
                if(!deferredName && Text(buffer.Type.Index) is not ("bool" or "byte" or "sbyte" or "short" or "ushort" or "int" or "uint" or "long" or "ulong" or "char" or "float" or "double"))
                    Error(buffer.Type.Index,"A fixed buffer requires a permitted primitive element type; named element denotation is deferred in CSharp3 and later.");
                foreach(var modifier in SyntaxView.Cast<FixedBufferMemberClassMember>(tree,node).Modifiers)
                    if(Text(modifier.Index)=="static")Error(modifier.Index,"A fixed buffer declaration cannot be static.");
            }
            if(kind is "PartialModifier" or "ExtendedPartialMethodModifier" or "PartialRecordModifier")
            {
                int owner=Ancestor(node,"ClassDeclaration","StructDeclaration","InterfaceDeclaration","RecordDeclaration","EnumDeclaration","NamedBaseEnumDeclaration","DelegateDeclaration","MemberDeclaration");
                if(version.Major>=3 && owner>=0 && Kind(owner)=="MemberDeclaration" &&
                    Kind(SyntaxView.Cast<MemberDeclarationNode>(tree,owner).Body.Index)=="MethodDeclaration")continue;
                if(owner<0 || Kind(owner) is not ("ClassDeclaration" or "StructDeclaration" or "InterfaceDeclaration" or "RecordDeclaration"))
                    Error(node,"This composition supports partial class, struct and interface declarations only.");
                else
                {
                    var modifiers=Kind(owner) switch
                    {
                        "ClassDeclaration"=>SyntaxView.Cast<ClassDeclarationNode>(tree,owner).Modifiers,
                        "StructDeclaration"=>SyntaxView.Cast<StructDeclarationNode>(tree,owner).Modifiers,
                        "RecordDeclaration"=>RecordDeclarationNode.Create(tree,owner).Modifiers,
                        _=>SyntaxView.Cast<InterfaceDeclarationNode>(tree,owner).Modifiers
                    };
                    if(modifiers.Count==0 || modifiers[modifiers.Count-1].Index!=node)
                        Error(node,"The partial modifier must occur once after the ordinary type modifiers.");
                }
            }
            if (kind == "ExternLocalFunction")
            {
                var function = ExternLocalFunctionLocalFunctionDeclaration.Create(tree, node);
                if (function.Modifiers.Index >= 0)
                {
                    var names = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var modifier in function.Modifiers.Items)
                    {
                        if (modifier.Index >= 0 && !names.Add(Text(modifier.Index)))
                            Error(modifier.Index, "An external local function modifier can occur only once.");
                    }
                    if (function.Ref.HasValue && names.Contains("async"))
                        Error(function.Ref.Value.Index, "An async external local function cannot return by reference.");
                }
            }
            if (version.Major < 9 && kind is ("FixedParameter" or "ParameterArray" or "AnnotatedParameterArray" or "TypeParameter") &&
                tree.ChildCount(node) > 0 &&
                Ancestor(node, "LocalFunctionHeader", "MethodDeclaration", "LambdaExpression", "AnonymousMethodExpression") is var header &&
                header >= 0 && Kind(header) == "LocalFunctionHeader")
            {
                var attributes = kind switch
                {
                    "FixedParameter" => FixedParameterNode.Create(tree, node).Attributes,
                    "ParameterArray" => ParameterArrayNode.Create(tree, node).Attributes,
                    "AnnotatedParameterArray" => AnnotatedParameterArrayAdditionalParameterArray.Create(tree, node).Attributes,
                    _ => TypeParameterNode.Create(tree, node).Attributes,
                };
                if (attributes.Count > 0) Error(attributes[0].Index, "Attributes on local function parameters require C# 9.");
            }
            if(kind is "PropertyDeclaration" or "IndexerDeclaration")
            {
                var items=kind=="PropertyDeclaration"?SyntaxView.Cast<PropertyDeclarationNode>(tree,node).Accessors:SyntaxView.Cast<IndexerDeclarationNode>(tree,node).Accessors;
                int count = 0;
                bool overriding = false;
                bool isStatic = false;
                bool isExtern = false;
                bool isAbstract = false;
                bool memberReadonly = false;
                bool isPartialProperty = false;
                int member = Ancestor(node, "MemberDeclaration");
                if (member >= 0)
                    foreach (var modifier in MemberDeclarationNode.Create(tree, member).Modifiers)
                    {
                        string text = Text(modifier.Index);
                        overriding |= text == "override";
                        isStatic |= text == "static";
                        isExtern |= text == "extern";
                        isAbstract |= text == "abstract";
                        memberReadonly |= text == "readonly";
                        isPartialProperty |= PartialPropertyModifierModifier.Is(tree, modifier.Index);
                    }

                int readonlyAccessorCount = 0;
                bool hasInitAccessor = false;
                bool hasAccessorBody = false;
                bool hasSetAccessor = false;
                int bodylessAccessor = SyntaxTree.NoNode;
                foreach (var item in items)
                {
                    int readonlyKeyword = SyntaxTree.NoNode;
                    bool isInit = item.Keyword.Index >= 0 && Kind(item.Keyword.Index) == "InitAccessorKeyword";
                    bool semicolon = Text(item.Body.Index) == ";";
                    hasInitAccessor |= isInit;
                    hasSetAccessor |= item.Keyword.Index >= 0 && Kind(item.Keyword.Index) == "ContextualSet";
                    hasAccessorBody |= !semicolon;
                    if (semicolon && bodylessAccessor == SyntaxTree.NoNode)
                        bodylessAccessor = item.Keyword.Index;
                    bool hasAccessibility = item.Modifiers.HasValue;
                    if (item.Modifiers.HasValue)
                    {
                        int modifiers = item.Modifiers.Value.Index;
                        if (IsRecordStruct(tree, ContainingType(node)) && HasKeywordToken(modifiers, "protected"))
                            Error(modifiers, "A record struct accessor cannot declare protected accessibility.");
                        if (ReadonlyAccessorModifierAccessorModifiers.Is(tree, modifiers))
                        {
                            var view = ReadonlyAccessorModifierAccessorModifiers.Create(tree, modifiers);
                            readonlyKeyword = view.Keyword.Index;
                            hasAccessibility = view.Accessibility.HasValue;
                        }
                        else if (AccessibilityBeforeReadonlyAccessorModifierAccessorModifiers.Is(tree, modifiers))
                            readonlyKeyword = AccessibilityBeforeReadonlyAccessorModifierAccessorModifiers.Create(tree, modifiers).Keyword.Index;
                    }
                    if (hasAccessibility) count++;
                    if (readonlyKeyword >= 0)
                    {
                        readonlyAccessorCount++;
                        if (version.Major < 8)
                            issues.Add(new("CSN2011", "Readonly accessors require C# 8.",
                                tree.Span(readonlyKeyword), IssueCategory.UnavailableFeature));
                        else if (isInit)
                            Error(readonlyKeyword, "An init accessor cannot be marked readonly.");
                        else if (!InStruct(node) || isStatic)
                            Error(readonlyKeyword, "A readonly accessor requires an instance property or indexer in a struct.");
                        else if (memberReadonly)
                            Error(readonlyKeyword, "A readonly member cannot also declare a readonly accessor.");
                        else if (items.Count != 2 || readonlyAccessorCount > 1)
                            Error(readonlyKeyword, "Apply readonly to the member when all accessors are readonly.");
                    }
                    if (!isExtern && !isPartialProperty && (memberReadonly || readonlyKeyword >= 0) &&
                        item.Keyword.Index >= 0 && Kind(item.Keyword.Index) == "ContextualSet" &&
                        semicolon)
                        Error(readonlyKeyword >= 0 ? readonlyKeyword : item.Keyword.Index,
                            "An automatically implemented set accessor cannot be readonly.");
                }
                if (kind == "PropertyDeclaration" && hasSetAccessor && !hasAccessorBody &&
                    !isStatic && !isAbstract && !isExtern && !isPartialProperty && InExplicitlyReadonlyStruct(node))
                {
                    var property = PropertyDeclarationNode.Create(tree, node);
                    if (property.Name.Index >= 0 && !property.Ref.HasValue)
                        issues.Add(new("CSN2096", "An automatically implemented instance property of a readonly struct cannot have a set accessor.",
                            property.Name.Span, IssueCategory.Syntax));
                }
                if (hasInitAccessor && bodylessAccessor >= 0 && !isAbstract && !isExtern && !isPartialProperty)
                {
                    int containingType = Ancestor(node, "ClassDeclaration", "StructDeclaration", "InterfaceDeclaration", "RecordDeclaration");
                    bool inInterface = containingType >= 0 && Kind(containingType) == "InterfaceDeclaration";
                    if (kind == "IndexerDeclaration")
                    {
                        if (!inInterface || hasAccessorBody)
                            Error(bodylessAccessor, "A concrete indexer accessor requires a body.");
                    }
                    else if (hasAccessorBody && inInterface)
                        Error(bodylessAccessor, "An interface property with accessor bodies cannot have a field-backed accessor.");
                }
                if(count>1 || count==1 && items.Count!=2 && !overriding)Error(node,"Accessor accessibility requires two accessors unless overriding, and may appear on only one.");
                if(count>0 && kind=="PropertyDeclaration")
                {
                    var property=SyntaxView.Cast<PropertyDeclarationNode>(tree,node);
                    if(property.NamePrefix.HasValue || property.NameExtension.HasValue || property.Name.Parts.Count>1)
                        Error(node,"Explicit-interface properties cannot declare accessor accessibility.");
                }
                if (allowsStructInitializers && kind == "PropertyDeclaration" && !isStatic && !isAbstract && !isExtern)
                {
                    var property = PropertyDeclarationNode.Create(tree, node);
                    if (property.Initializer.HasValue && (hasFieldKeyword ? HasBackingStorage(tree, property)
                        : !hasAccessorBody && !isPartialProperty))
                        TrackStructInitializer(ContainingType(node), property.Initializer.Value.Index);
                }
                if(count>0 && kind=="IndexerDeclaration")
                {
                    var indexer=SyntaxView.Cast<IndexerDeclarationNode>(tree,node);
                    // The optional qualifier is an empty first slot on a simple indexer.
                    if(Text(indexer.Name.Index)!="this")Error(node,"Explicit-interface indexers cannot declare accessor accessibility.");
                }
            }
            if(kind=="GenericConstraints")
            {
                int owner=Ancestor(node,"ClassDeclaration","StructDeclaration","InterfaceDeclaration","RecordDeclaration","UnionDeclaration","DelegateDeclaration","MethodDeclaration","InterfaceMethod","GenericLocalFunctionSignature","ExtensionBlock");
                bool parameters=owner>=0 && (Kind(owner) switch
                {
                    "ClassDeclaration"=>SyntaxView.Cast<ClassDeclarationNode>(tree,owner).TypeParameters.HasValue,
                    "RecordDeclaration"=>RecordDeclarationNode.Create(tree,owner).TypeParameters.HasValue,
                    "UnionDeclaration"=>UnionDeclarationNode.Create(tree,owner).TypeParameters.HasValue,
                    "StructDeclaration"=>SyntaxView.Cast<StructDeclarationNode>(tree,owner).TypeParameters.HasValue,
                    "InterfaceDeclaration"=>SyntaxView.Cast<InterfaceDeclarationNode>(tree,owner).TypeParameters.HasValue,
                    "DelegateDeclaration"=>SyntaxView.Cast<DelegateDeclarationNode>(tree,owner).TypeParameters.HasValue,
                    "MethodDeclaration"=>SyntaxView.Cast<MethodDeclarationNode>(tree,owner).TypeParameters.HasValue,
                    "InterfaceMethod"=>SyntaxView.Cast<InterfaceMethodNode>(tree,owner).TypeParameters.HasValue,
                    "GenericLocalFunctionSignature"=>GenericLocalFunctionSignatureNode.Create(tree,owner).TypeParameters.Index!=SyntaxTree.NoNode,
                    "ExtensionBlock"=>ExtensionBlockNode.Create(tree,owner).TypeParameters.HasValue,
                    _=>false
                });
                if(!parameters)Error(node,"Constraint clauses require type parameters on the owning declaration.");
            }
            if (kind is ("NamedParamsParameter" or "ScopedParamsParameter") && IsOperatorParameter(node))
                Error(node, "An operator parameter cannot have the params modifier.");

            if (version.Major >= 2 && kind == "FixedParameter")
            {
                var parameter = FixedParameterNode.Create(tree, node);
                if (parameter.Mode.HasValue)
                {
                    int mode = parameter.Mode.Value.Index;
                    if (Kind(mode) is not ("InParameter" or "RefReadonlyParameter") &&
                        Ancestor(node, "IndexerParameterList") >= 0)
                        Error(node, "Indexer parameters cannot have ref or out modifiers.");
                    if (RefReadonlyParameterNode.Is(tree, mode) && IsOperatorParameter(node))
                        Error(mode, "An operator parameter cannot be passed by ref readonly.");
                }
            }
            if(kind=="ConstraintClause")
            {
                var items=SyntaxView.Cast<ConstraintClauseNode>(tree,node).Items;
                bool hasStruct=false;foreach(var item in items)hasStruct |= Text(item.Index).Trim()=="struct";
                bool AllowsRefStruct(int constraint) => constraint >= 0 && tree.ChildCount(constraint) > 0 &&
                    AllowsRefStructConstraintConstraintExtension.Is(tree, tree.Child(constraint, 0));
                int lastConstructorPosition = items.Count - 1;
                if (lastConstructorPosition >= 0 && AllowsRefStruct(items[lastConstructorPosition].Index))
                    lastConstructorPosition--;
                bool hasClassConstraint = false;
                for(int i=0;i<items.Count;i++)
                {
                    int item = items[i].Index;
                    if (AllowsRefStruct(item))
                    {
                        if (i != items.Count - 1) Error(item, "The allows ref struct anti-constraint must be last.");
                        if (hasClassConstraint) Error(item, "The allows ref struct anti-constraint cannot be combined with a class constraint.");
                        continue;
                    }
                    string text=Text(item).Trim();
                    hasClassConstraint |= text == "class";
                    if((text is "class" or "struct") && i!=0)Error(items[i].Index,"A class or struct constraint must be first.");
                    int first=FirstLeaf(items[i].Index);
                    if(Text(first)=="new" && hasStruct)
                        Error(items[i].Index,"A struct constraint cannot be combined with a constructor constraint.");
                    var pending=new Stack<int>();pending.Push(items[i].Index);
                    while(pending.TryPop(out int part))
                    {
                        string constraintKind = Kind(part);
                        if (constraintKind is ("NullableClassConstraint" or "NotNullConstraint" or "UnmanagedConstraintCandidate"))
                        {
                            hasClassConstraint |= constraintKind == "NullableClassConstraint";
                            if (version.Major >= 8 && i != 0)
                                Error(items[i].Index, "A primary constraint must be first.");
                            break;
                        }
                        if (CSharp8NullablePolicy.IsAnnotatedArray(tree, part))
                        {
                            Error(part, "A named constraint cannot use an array type.");
                            break;
                        }
                        if(constraintKind=="TypeSyntax")
                        {
                            var type=SyntaxView.Cast<TypeSyntaxTypeReference>(tree,part);
                            if (type.Element.Index < 0) break;
                            string element = Kind(type.Element.Index);
                            if(type.Ranks.Count>0 || element is "PointerTypeName" or "VoidPointerTypeName" or "FunctionPointerTypeName" ||
                                element == "NullableTypeName" && (version.Major < 8 ||
                                    !CSharp8NullablePolicy.AllowsNullableNamedConstraint(tree, type.Element.Index)) ||
                                Kind(type.Element.Index)=="BuiltinTypeName" && Text(type.Element.Index) is not ("object" or "string"))
                                Error(part,"A named constraint requires a class/interface/type-parameter name, not a value, nullable, pointer or array type.");
                            break;
                        }
                        for(int child=tree.ChildCount(part)-1;child>=0;child--){int c=tree.Child(part,child);if(c!=SyntaxTree.NoNode)pending.Push(c);}
                    }
                    if(Text(first)=="new" && i!=lastConstructorPosition)
                        Error(items[i].Index,"A constructor constraint must be last.");
                }
            }
            if(kind is "Accessor" or "InterfaceAccessor" or "EventAccessor" or "ArrowEventAccessor")
            {
                if(tree.ChildCount(node)<3)continue;
                int keyword=kind switch {
                    "Accessor"=>SyntaxView.Cast<AccessorNode>(tree,node).Keyword.Index,
                    "InterfaceAccessor"=>SyntaxView.Cast<InterfaceAccessorNode>(tree,node).Keyword.Index,
                    "EventAccessor"=>SyntaxView.Cast<EventAccessorNode>(tree,node).Keyword.Index,
                    _=>SyntaxView.Cast<ArrowEventAccessorNode>(tree,node).Keyword.Index};
                int owner=Ancestor(node,"PropertyDeclaration","IndexerDeclaration","InterfaceProperty","InterfaceIndexer","EventPropertyDeclaration","ExpressionBodiedEventProperty");
                if(owner>=0)
                {
                    if(!accessors.TryGetValue(owner,out var names))accessors[owner]=names=new(StringComparer.Ordinal);
                    string keywordName=Text(keyword);
                    if(UnicodePolicy.TryNormalize(keywordName,version,true,out var normalizedKeyword))keywordName=normalizedKeyword;
                    if (!names.Add(keywordName))
                        Error(keyword, "An accessor kind can occur only once in this declaration.");
                    else if ((keywordName == "init" && names.Contains("set")) || (keywordName == "set" && names.Contains("init")))
                        Error(keyword, "A declaration cannot contain both set and init accessors.");
                    if (keywordName == "init")
                    {
                        if (Static(owner))
                            Error(keyword, "An init accessor requires an instance property or indexer.");
                        bool returnsByReference = Kind(owner) switch
                        {
                            "PropertyDeclaration" => PropertyDeclarationNode.Create(tree, owner).Ref.HasValue,
                            "IndexerDeclaration" => IndexerDeclarationNode.Create(tree, owner).Ref.HasValue,
                            "InterfaceProperty" => InterfacePropertyNode.Create(tree, owner).Ref.HasValue,
                            "InterfaceIndexer" => InterfaceIndexerNode.Create(tree, owner).Ref.HasValue,
                            _ => false
                        };
                        if (returnsByReference)
                            Error(keyword, "A ref-returning property or indexer cannot have an init accessor.");
                    }
                }
            }
            if(kind=="DestructorDeclaration" && InStruct(node))
                Error(node,"A struct declaration cannot contain a destructor.");
            if(kind=="ConstructorDeclaration" && tree.ChildCount(node)>=4)
            {
                var constructor=SyntaxView.Cast<ConstructorDeclarationNode>(tree,node);
                int type = ContainingType(node);
                bool definingPartial = version.Major >= 14 && CheckPartialConstructor(constructor, type);
                if (Text(constructor.Name.Index) == "extension")
                {
                    int typeName = type < 0 ? SyntaxTree.NoNode : TypeName(type, Kind(type));
                    if (hasExtensionMembers)
                        Error(constructor.Name.Index, "An extension block cannot have declaration modifiers or attributes.");
                    else if (!UnicodePolicy.TryNormalize(Text(typeName), version, true, out string name) || name != "extension")
                        issues.Add(CSharpSyntaxPolicy.UnavailableFeature("Extension blocks require C# 14.", constructor.Name.Span));
                }
                bool parameters=HasParameters(constructor.Parameters.Index);
                if(Static(node))
                {
                    if(parameters)Error(node,"A static constructor must have an empty parameter list.");
                    if(constructor.Initializer.HasValue)Error(node,"A static constructor cannot have a constructor initializer.");
                }
                else
                {
                    bool hasPrimaryConstructor = HasPrimaryConstructor(type);
                    int initializer = constructor.Initializer.HasValue
                        ? constructor.Initializer.Value.Index : SyntaxTree.NoNode;
                    string target = initializer >= 0 && tree.ChildCount(initializer) >= 2
                        ? Text(tree.Child(initializer, 1)) : "";
                    if (UnionDeclarationNode.Is(tree, type))
                    {
                        int declaration = Ancestor(node, "MemberDeclaration");
                        if (MemberDeclarationNode.Is(tree, declaration) && tree.ChildCount(declaration) >= 3)
                        {
                            bool isPublic = HasModifier(MemberDeclarationNode.Create(tree, declaration).Modifiers, "public");
                            if (!parameters && !isPublic)
                                Error(node, "An explicit parameterless union constructor must be public.");
                            else if (isPublic && CountParameters(tree, constructor.Parameters, allowParams: true) == 1)
                                Error(constructor.Parameters.Index, "A union cannot declare a public constructor with one parameter.");
                        }
                        if (!definingPartial && target != "this")
                            Error(constructor.Name.Index, "A union instance constructor requires a this initializer.");
                        continue;
                    }
                    if (hasPrimaryConstructor && target != "this" && !definingPartial)
                        Error(constructor.Name.Index, "An instance constructor must chain to the primary constructor with this(...).");
                    bool isRecordStruct = IsRecordStruct(tree, type);
                    if (type < 0 || (!isRecordStruct && Kind(type) != "StructDeclaration")) continue;
                    if (!allowsStructInitializers)
                    {
                        if (!parameters) RequiresCSharp10(node, "Explicit parameterless struct constructors");
                        continue;
                    }

                    (instanceConstructors ??= new()).Add(type);
                    if (hasPrimaryConstructor && !parameters)
                        (parameterlessPrimaryStructConstructors ??= new()).Add(type);
                    int member = Ancestor(node, "MemberDeclaration");
                    if (!parameters && member >= 0 && tree.ChildCount(member) >= 3 &&
                        !HasModifier(MemberDeclarationNode.Create(tree, member).Modifiers, "public"))
                        Error(node, "An explicit parameterless struct constructor must be public.");
                    if (constructor.Initializer.HasValue)
                    {
                        if (target == "base")
                        {
                            if (!hasPrimaryConstructor)
                                Error(initializer, "A struct constructor cannot call a base constructor.");
                        }
                        else if (initializer >= 0 && tree.ChildCount(initializer) >= 3)
                        {
                            int arguments = tree.Child(initializer, 2);
                            if (ArgumentsNode.Is(tree, arguments) && tree.ChildCount(arguments) >= 3 &&
                                ArgumentsNode.Create(tree, arguments).Items.Count == 0)
                            {
                                if (!parameters)
                                    Error(initializer, "A parameterless struct constructor cannot call itself.");
                                else if (hasPrimaryConstructor && target == "this")
                                    (emptyPrimaryStructChains ??= new()).Add((type, initializer));
                            }
                        }
                    }
                    else if (!definingPartial && isRecordStruct && RecordDeclarationNode.Create(tree, type).Parameters.HasValue)
                        Error(node, "A record struct constructor must chain to the positional constructor.");
                }
            }
            if (kind == "VariableDeclarator" && tree.ChildCount(node) >= 2 &&
                VariableDeclaratorNode.Create(tree, node).Initializer is { HasValue: true } fieldInitializer)
            {
                int declaration = Ancestor(node, "VariableDeclaration");
                int field = declaration >= 0 ? tree.Parent(declaration) : -1;
                if (field < 0 || Kind(field) is not ("FieldDeclaration" or "EventFieldDeclaration") || Static(field)) continue;
                if (allowsStructInitializers)
                    TrackStructInitializer(ContainingType(field), fieldInitializer.Value.Index);
                else if (InStruct(field))
                    RequiresCSharp10(node, "Struct instance field initializers");
            }
        }
        if (emptyPrimaryStructChains is not null)
            foreach (var (type, initializer) in emptyPrimaryStructChains)
            {
                var declaration = StructDeclarationNode.Create(tree, type);
                if (parameterlessPrimaryStructConstructors?.Contains(type) == true ||
                    HasModifier(declaration.Modifiers, "partial"))
                    continue;

                var primary = PrimaryStructConstructorStructPrimaryConstructor.Create(tree, declaration.PrimaryConstructor.Value.Index);
                if (tree.ChildCount(primary.Index) > 0 && primary.Parameters.Index >= 0 && HasParameters(primary.Parameters.Index))
                    Error(initializer, "A struct constructor cannot chain to an implicit parameterless constructor when a primary constructor has parameters.");
            }
        if (structInitializers is not null)
            foreach (var (type, initializer) in structInitializers)
            {
                if (instanceConstructors?.Contains(type) == true || HasPrimaryConstructor(type) ||
                    (IsRecordStruct(tree, type) && RecordDeclarationNode.Create(tree, type).Parameters.HasValue))
                    continue;
                // Another part may provide the constructor, including in a different file.
                if (DeclarationModifiers(type, Kind(type)) is { } modifiers && !HasModifier(modifiers, "partial"))
                    Error(initializer, "A struct with instance initializers must declare an instance constructor.");
            }
        for(int node=0;node<tree.NodeCount;node++)
            if(Kind(node) is ("EventPropertyDeclaration" or "ExpressionBodiedEventProperty") &&
                (!accessors.TryGetValue(node,out var names)||!names.Contains("add")||!names.Contains("remove")))
                Error(node,"An event accessor declaration requires both add and remove.");
        return issues.AsReadOnly();
    }
}
