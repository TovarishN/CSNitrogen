using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

/// <summary>Source-local ref restrictions. Referent binding, writability and escape analysis are separate.</summary>
internal static class CSharp7RefPolicy
{
    internal static bool IsFunctionBoundary(string name) => name is "MethodDeclaration" or "SynchronousLocalFunction" or "AsynchronousLocalFunction" or "ExternLocalFunction" or
        "LambdaExpression" or "AnonymousMethodExpression" or "StaticLambdaExpression" or "StaticAnonymousMethodExpression" or "Accessor" or "IndexerDeclaration" or "EventAccessor" or "ArrowEventAccessor" or
        "ConstructorDeclaration" or "DestructorDeclaration" or "InstanceOperatorDeclaration" or "ExplicitInterfaceInstanceOperatorDeclaration" or "OperatorDeclaration" or "ConversionDeclaration" or "CheckedOperatorDeclaration" or "CheckedConversionDeclaration" or
        "ExpressionBodiedProperty" or "ExpressionBodiedIndexer" || CSharp11StaticInterfacePolicy.IsQualifiedOperator(name);

    internal static bool IsRefLocal(string kind) => kind is "RefLocalStatement" or "ReadonlyRefLocalStatement" or "RefForInitializer" or "ReferenceForeach" or "ScopedReferenceDeclaration" or "ScopedReferenceForeach";

    internal static bool IsInputParameter(SyntaxTree tree, int node)
    {
        var mode = FixedParameterNode.Create(tree, node).Mode;
        return mode.HasValue && tree.Language!.GetKindName(tree.Kind(mode.Value.Index)) is "InParameter" or "InThisParameter";
    }

    internal static void Check(SyntaxTree tree, int node, string kind, List<ParseIssue> issues,
        Dictionary<int, bool>? iteratorOwners, bool scopedValueLocal, Version version)
    {
        string Kind(int index) => tree.Language!.GetKindName(tree.Kind(index));
        void Error(string message, string code = "CSN2072") => issues.Add(new(code, message, tree.Span(node), IssueCategory.Syntax));

        int Ancestor(int index, params string[] kinds)
        {
            for (int parent = tree.Parent(index); parent >= 0; parent = tree.Parent(parent))
                if (kinds.Contains(Kind(parent), StringComparer.Ordinal)) return parent;
            return SyntaxTree.NoNode;
        }

        bool? ExplicitLambdaReturnsByRef(int lambda, string lambdaKind)
        {
            if (lambda < 0 || tree.ChildCount(lambda) < 6) return null;
            var returnType = lambdaKind switch
            {
                "LambdaExpression" => LambdaExpressionExpression.Create(tree, lambda).Return,
                "StaticLambdaExpression" => StaticLambdaExpressionExpression.Create(tree, lambda).Return,
                _ => default,
            };
            return returnType.HasValue && tree.ChildCount(returnType.Value.Index) >= 2
                ? ExplicitLambdaReturnTypeLambdaReturnType.Create(tree, returnType.Value.Index).Ref.HasValue
                : null;
        }

        bool RefProperty(int owner) => owner >= 0 && Kind(owner) switch
        {
            "PropertyDeclaration" => PropertyDeclarationNode.Create(tree, owner).Ref.HasValue,
            "IndexerDeclaration" => IndexerDeclarationNode.Create(tree, owner).Ref.HasValue,
            "InterfaceProperty" => InterfacePropertyNode.Create(tree, owner).Ref.HasValue,
            "InterfaceIndexer" => InterfaceIndexerNode.Create(tree, owner).Ref.HasValue,
            "ExpressionBodiedProperty" => ExpressionBodiedPropertyMemberDeclarationExtension.Create(tree, owner).Ref.HasValue,
            "ExpressionBodiedIndexer" => ExpressionBodiedIndexerMemberDeclarationExtension.Create(tree, owner).Ref.HasValue,
            _ => false,
        };

        int Property(int accessor) => Ancestor(accessor, "PropertyDeclaration", "IndexerDeclaration", "InterfaceProperty", "InterfaceIndexer",
            "EventPropertyDeclaration", "ExpressionBodiedEventProperty");

        bool HasYield(int function)
        {
            bool includeAccessors = Kind(function) == "IndexerDeclaration";
            var pending = new Stack<int>();
            pending.Push(function);
            while (pending.TryPop(out int current))
            {
                string currentKind = Kind(current);
                if (current != function && IsFunctionBoundary(currentKind) && !(includeAccessors && currentKind == "Accessor"))
                    continue;
                if (currentKind is "YieldReturnStatement" or "YieldBreakStatement") return true;
                for (int child = 0; child < tree.ChildCount(current); child++)
                {
                    int index = tree.Child(current, child);
                    if (index >= 0) pending.Push(index);
                }
            }
            return false;
        }

        bool RefFunction(int owner, string ownerKind) => ownerKind switch
        {
            "MethodDeclaration" => MethodDeclarationNode.Create(tree, owner).Ref.HasValue,
            "SynchronousLocalFunction" => SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree, owner).Ref.HasValue,
            "Accessor" => RefProperty(Property(owner)),
            _ => RefProperty(owner),
        };

        if (kind is "Accessor" or "InterfaceAccessor")
        {
            int property = Property(node);
            if (!RefProperty(property)) return;
            int keyword = kind == "Accessor"
                ? AccessorNode.Create(tree, node).Keyword.Index : InterfaceAccessorNode.Create(tree, node).Keyword.Index;
            if (keyword >= 0 && tree.GetText(keyword).SequenceEqual("set"))
                Error("A ref-returning property or indexer cannot declare a setter.");
            else if (kind == "Accessor")
            {
                int body = AccessorNode.Create(tree, node).Body.Index;
                if (body >= 0 && tree.GetText(body).SequenceEqual(";"))
                {
                    int member = Ancestor(property, "MemberDeclaration");
                    if (member >= 0)
                        foreach (var modifier in MemberDeclarationNode.Create(tree, member).Modifiers)
                            if (tree.GetText(modifier.Index) is "abstract" or "extern" ||
                                PartialPropertyModifierModifier.Is(tree, modifier.Index)) return;
                    Error("A concrete ref-returning accessor requires a body.");
                }
            }
            return;
        }

        if (kind is "LambdaExpression" or "StaticLambdaExpression")
        {
            if (ExplicitLambdaReturnsByRef(node, kind) != true) return;
            if (CSharp5ContextPolicy.IsAsyncFunction(tree, node))
                Error("An async function cannot return by reference.");
            else
            {
                int body = kind == "LambdaExpression" ? LambdaExpressionExpression.Create(tree, node).Body.Index
                    : StaticLambdaExpressionExpression.Create(tree, node).Body.Index;
                if (body >= 0 && Kind(body) is not ("Block" or "RefLambdaBody" or "ThrowExpression"))
                    Error("A ref-returning lambda requires a ref return.");
            }
            return;
        }

        bool refReturn = kind is "RefReturnStatement" or "RefLambdaBody";
        bool ordinaryReturn = kind == "JumpStatement" && tree.GetText(node).StartsWith("return", StringComparison.Ordinal);
        bool valueReturn = ordinaryReturn;
        if (kind == "ExpressionClause")
        {
            var clause = ExpressionClauseNode.Create(tree, node);
            refReturn = clause.Ref.HasValue;
            valueReturn = !refReturn && !ThrowExpressionExpression.Is(tree, clause.Value.Index);
        }
        if (kind == "MethodDeclaration")
        {
            if (RefFunction(node, kind) && CSharp5ContextPolicy.IsAsyncFunction(tree, node)) Error("An async function cannot return by reference.");
            return;
        }
        bool refLocal = IsRefLocal(kind);
        bool inputParameter = kind == "FixedParameter";
        if (!refReturn && !valueReturn && !refLocal && !inputParameter && !scopedValueLocal) return;
        int owner = tree.Parent(node);
        bool insideFinally = false;
        while (owner >= 0 && !IsFunctionBoundary(Kind(owner)))
        {
            insideFinally |= Kind(owner) == "FinallyClause";
            owner = tree.Parent(owner);
        }

        if (insideFinally && (ordinaryReturn || kind == "RefReturnStatement"))
            Error("A return statement cannot leave a finally block.", "CSN2087");

        string ownerKind = owner < 0 ? "" : Kind(owner);
        if (scopedValueLocal)
        {
            if (owner >= 0 && CSharp5ContextPolicy.IsAsyncFunction(tree, owner))
                issues.Add(CSharpSyntaxPolicy.UnavailableFeature(
                    "Scoped locals in async functions require C# 13.", tree.Span(node)));
            return;
        }
        if (refLocal || inputParameter)
        {
            if (iteratorOwners is not null && owner >= 0)
            {
                if (refLocal && CSharp5ContextPolicy.IsAsyncFunction(tree, owner)) Error("Ref local declarations in async functions require C# 13.");
                else
                {
                    if (!iteratorOwners.TryGetValue(owner, out bool iterator))
                        iteratorOwners[owner] = iterator = HasYield(owner);
                    if (iterator) Error(inputParameter
                        ? "Iterator members cannot declare in parameters."
                        : "Ref local declarations in iterators require C# 13.");
                }
            }
            return;
        }
        if (ownerKind is "LambdaExpression" or "AnonymousMethodExpression" or "StaticLambdaExpression" or "StaticAnonymousMethodExpression")
        {
            bool? explicitRef = ExplicitLambdaReturnsByRef(owner, ownerKind);
            if (explicitRef.HasValue && refReturn != explicitRef.Value)
                Error(refReturn ? "A ref return requires a ref-returning lambda." : "A ref-returning lambda requires a ref return.");
            else if (!explicitRef.HasValue && refReturn && CSharp5ContextPolicy.IsAsyncFunction(tree, owner))
                Error("An async function cannot return by reference.");
            return; // An inferred non-async lambda's return mode depends on its target delegate.
        }
        if (ordinaryReturn)
        {
            int returnType = ownerKind switch
            {
                "MethodDeclaration" => MethodDeclarationNode.Create(tree, owner).Return.Index,
                "SynchronousLocalFunction" => SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree, owner).Return.Index,
                "AsynchronousLocalFunction" => AsynchronousLocalFunctionLocalFunctionDeclaration.Create(tree, owner).Return.Index,
                _ => SyntaxTree.NoNode,
            };
            if (returnType >= 0 && tree.GetText(returnType).SequenceEqual("void"))
            {
                var statement = tree.GetText(node);
                int operandStart = version.Major == 7
                    ? CSharpTrivia.SkipUnicode4(statement, "return".Length)
                    : CSharpTrivia.Skip(statement, "return".Length);
                if (operandStart < statement.Length && statement[operandStart] != ';')
                    Error("A void method or local function cannot return a value.", "CSN2088");
            }
        }

        if (refReturn != RefFunction(owner, ownerKind))
            Error(refReturn ? "A ref return requires a ref-returning declaration." : "A ref-returning declaration requires a ref return.");
    }

    internal static void CheckRefLocalsInAsyncTopLevelStatements(SyntaxTree tree, int sequence, List<ParseIssue> issues)
    {
        bool hasAwait = false;
        List<int>? refLocals = null;
        List<int>? scopedValueLocals = null;
        var pending = new Stack<int>();
        pending.Push(sequence);
        while (pending.TryPop(out int node))
        {
            string kind = tree.Language!.GetKindName(tree.Kind(node));
            if (kind is "SynchronousLocalFunction" or "AsynchronousLocalFunction" or "ExternLocalFunction" or
                "LambdaExpression" or "AnonymousMethodExpression" or "StaticLambdaExpression" or "StaticAnonymousMethodExpression")
                continue;

            hasAwait |= CSharp5ContextPolicy.IsAwaitOperation(kind);
            if (IsRefLocal(kind))
                (refLocals ??= []).Add(node);
            else if (CSharp11ScopedPolicy.IsScopedValueLocal(tree, node, kind))
                (scopedValueLocals ??= []).Add(node);
            for (int child = tree.ChildCount(node) - 1; child >= 0; child--)
            {
                int index = tree.Child(node, child);
                if (index >= 0)
                    pending.Push(index);
            }
        }

        if (hasAwait && refLocals is not null)
            foreach (int node in refLocals)
                issues.Add(new("CSN2072", "Ref local declarations in async top-level statements require C# 13.",
                    tree.Span(node), IssueCategory.Syntax));
        if (hasAwait && scopedValueLocals is not null)
            foreach (int node in scopedValueLocals)
                issues.Add(CSharpSyntaxPolicy.UnavailableFeature(
                    "Scoped locals in async top-level statements require C# 13.", tree.Span(node)));
    }
}
