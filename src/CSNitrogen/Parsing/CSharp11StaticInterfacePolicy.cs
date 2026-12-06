using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal static class CSharp11StaticInterfacePolicy
{
    internal static bool IsEnabled(SyntaxTree tree, Version version) => version.Major >= 11 &&
        tree.Language!.Modules.Any(module => module.Name == "CSharp.StaticInterfaceMembers");

    internal static bool AllowsOptionalOperatorParameters(SyntaxTree tree, int node, Version version)
    {
        if (!IsEnabled(tree, version)) return false;
        int member = CSharp5ContextPolicy.ContainingMember(tree, node);
        if (member < 0 || !ExtendedInterfaceMemberInterfaceMemberExtension.Is(tree, tree.Parent(member)))
            return false;
        bool isStatic = false;
        bool specialStatic = false;
        foreach (var modifier in MemberDeclarationNode.Create(tree, member).Modifiers)
        {
            if (modifier.Index < 0) continue;
            var text = tree.GetText(modifier.Index);
            isStatic |= text.SequenceEqual("static");
            specialStatic |= text is "abstract" or "virtual" or "sealed";
        }
        return isStatic && specialStatic;
    }

    internal static bool IsQualifiedOperator(string kind) => kind is
        "ExplicitInterfaceOperatorDeclaration" or "ExplicitInterfaceCheckedOperatorDeclaration" or
        "ExplicitInterfaceConversionDeclaration" or "ExplicitInterfaceCheckedConversionDeclaration";

    private readonly record struct QualifiedOperator(ParameterListNode Parameters, int Body, int Operator, bool IsChecked, bool IsConversion);

    private static QualifiedOperator DescribeQualifiedOperator(SyntaxTree tree, int node, string kind)
    {
        switch (kind)
        {
            case "ExplicitInterfaceOperatorDeclaration":
                var op = ExplicitInterfaceOperatorDeclarationNode.Create(tree, node);
                return new(op.Parameters, op.Body.Index, op.Operator.Index, false, false);
            case "ExplicitInterfaceCheckedOperatorDeclaration":
                var checkedOperator = ExplicitInterfaceCheckedOperatorDeclarationNode.Create(tree, node);
                return new(checkedOperator.Parameters, checkedOperator.Body.Index, checkedOperator.Operator.Index, true, false);
            case "ExplicitInterfaceConversionDeclaration":
                var conversion = ExplicitInterfaceConversionDeclarationNode.Create(tree, node);
                return new(conversion.Parameters, conversion.Body.Index, conversion.Mode.Index, false, true);
            default:
                var checkedConversion = ExplicitInterfaceCheckedConversionDeclarationNode.Create(tree, node);
                return new(checkedConversion.Parameters, checkedConversion.Body.Index, checkedConversion.Mode.Index, true, true);
        }
    }

    internal static int QualifiedOperatorBody(SyntaxTree tree, int index, string kind) =>
        DescribeQualifiedOperator(tree, index, kind).Body;

    internal static void CheckParameters(SyntaxTree tree, ParameterListNode parameters, string token, bool isChecked,
        Action<int, string> error)
    {
        if (parameters.Index < 0) return;
        int count = CSharpDeclarationPolicy.CountOperatorParameters(tree, parameters, parameter =>
        {
            if (parameter.Mode.HasValue && tree.GetText(parameter.Mode.Value.Index) is "ref" or "out")
                error(parameter.Mode.Value.Index, "An operator parameter cannot be passed by ref or out.");
        });
        bool valid = token switch
        {
            "implicit" or "explicit" or "++" or "--" or "!" or "~" or "true" or "false" => count == 1,
            "+" when isChecked => count == 2,
            "+" or "-" => count is 1 or 2,
            _ => count == 2,
        };
        if (!valid)
            error(parameters.Index, "An interface operator requires a fixed parameter list of the appropriate arity.");
    }

    internal static void CheckInterfaceOperatorModifiers(int node, HashSet<string> modifiers, bool allowSealed,
        Action<int, string> error)
    {
        if (modifiers.Any(modifier => modifier is not ("public" or "static" or "extern" or "unsafe" or "abstract" or "virtual") &&
            !(allowSealed && modifier == "sealed")))
            error(node, "This modifier is unavailable on an interface operator or conversion.");
    }

    internal static void CheckQualifiedOperator(SyntaxTree tree, int node, string kind, HashSet<string> modifiers,
        bool inInterface, Action<int, string> error)
    {
        if (!modifiers.Contains("static"))
            error(node, "An explicit interface operator or conversion must be static.");
        if (modifiers.Any(modifier => modifier is not ("static" or "extern" or "unsafe") &&
            !(inInterface && modifier == "abstract")))
            error(node, "This modifier is unavailable on an explicit interface operator or conversion.");
        var op = DescribeQualifiedOperator(tree, node, kind);
        if (op.Operator >= 0)
            CheckParameters(tree, op.Parameters, op.IsConversion ? "explicit" : tree.GetText(op.Operator).ToString(), op.IsChecked, error);
        CheckBody(tree, op.Body, modifiers.Contains("abstract"), modifiers.Contains("extern"), error);
    }

    internal static bool HasExplicitName(SyntaxTree tree, int node, string kind)
    {
        switch (kind)
        {
            case "MethodDeclaration":
                var method = MethodDeclarationNode.Create(tree, node);
                return IsQualified(method.Name, method.NamePrefix.HasValue, method.NameExtension.HasValue);
            case "PropertyDeclaration":
                var property = PropertyDeclarationNode.Create(tree, node);
                return IsQualified(property.Name, property.NamePrefix.HasValue, property.NameExtension.HasValue);
            case "ExpressionBodiedProperty":
                var arrowProperty = ExpressionBodiedPropertyMemberDeclarationExtension.Create(tree, node);
                return IsQualified(arrowProperty.Name, arrowProperty.NamePrefix.HasValue, arrowProperty.NameExtension.HasValue);
            case "IndexerDeclaration":
                return IsQualifiedIndexer(tree, IndexerDeclarationNode.Create(tree, node).Name.Index);
            case "ExpressionBodiedIndexer":
                return IsQualifiedIndexer(tree, ExpressionBodiedIndexerMemberDeclarationExtension.Create(tree, node).Name.Index);
            case "ExplicitInterfaceEventDeclaration":
                var eventSignature = ExplicitInterfaceEventDeclarationNode.Create(tree, node);
                return IsQualified(eventSignature.Name, eventSignature.NamePrefix.HasValue, eventSignature.NameExtension.HasValue);
            case "EventPropertyDeclaration":
                var customEvent = EventPropertyDeclarationNode.Create(tree, node);
                return IsQualified(customEvent.Name, customEvent.NamePrefix.HasValue, customEvent.NameExtension.HasValue);
            case "ExpressionBodiedEventProperty":
                var arrowEvent = ExpressionBodiedEventPropertyMemberDeclarationExtension.Create(tree, node);
                return IsQualified(arrowEvent.Name, arrowEvent.NamePrefix.HasValue, arrowEvent.NameExtension.HasValue);
            default:
                return false;
        }
    }

    internal static void CheckClassImplementation(SyntaxTree tree, MemberDeclarationNode member, string kind,
        bool qualifiedOperator, bool enabled, Action<int, string> error)
    {
        int node = member.Body.Index;
        if (!enabled)
        {
            error(node, "Static explicit interface implementations require C# 11.");
            return;
        }

        var modifiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var modifier in member.Modifiers)
        {
            if (modifier.Index < 0) continue;
            if (!modifiers.Add(tree.GetText(modifier.Index).ToString()))
                error(modifier.Index, "A member modifier can occur only once.");
        }
        if (qualifiedOperator)
        {
            CheckQualifiedOperator(tree, node, kind, modifiers, inInterface: false, error);
            return;
        }

        if (modifiers.Any(modifier => modifier is not ("static" or "extern" or "unsafe") &&
            !(modifier == "async" && kind == "MethodDeclaration")))
            error(node, "This modifier is unavailable on a static explicit interface implementation.");

        bool isExtern = modifiers.Contains("extern");
        switch (kind)
        {
            case "IndexerDeclaration":
            case "ExpressionBodiedIndexer":
                error(node, "An explicit interface indexer must be an instance member.");
                break;
            case "MethodDeclaration":
                CheckBody(tree, MethodDeclarationNode.Create(tree, node).Body.Index, false, isExtern, error);
                break;
            case "PropertyDeclaration":
                foreach (var accessor in PropertyDeclarationNode.Create(tree, node).Accessors)
                {
                    if (InitAccessorKeywordAdditionalAccessorKeyword.Is(tree, accessor.Keyword.Index))
                        error(accessor.Keyword.Index, "A static property cannot have an init accessor.");
                    if (isExtern)
                        CheckBody(tree, accessor.Body.Index, false, isExtern, error);
                }
                break;
            default:
                if (isExtern)
                    error(node, "An extern static explicit interface member cannot have a body.");
                break;
        }
    }

    private static void CheckBody(SyntaxTree tree, int body, bool isAbstract, bool isExtern, Action<int, string> error)
    {
        if (body < 0) return;
        bool hasBody = !tree.GetText(body).SequenceEqual(";");
        if (isAbstract && isExtern)
            error(body, "An abstract interface member cannot be extern.");
        if (hasBody && (isAbstract || isExtern))
            error(body, "An abstract or extern interface member cannot have a body.");
        else if (!hasBody && !isAbstract && !isExtern)
            error(body, "This interface implementation requires a body or extern.");
    }

    private static bool IsQualifiedIndexer(SyntaxTree tree, int name) =>
        name >= 0 && !tree.GetText(name).SequenceEqual("this");

    private static bool IsQualified(QualifiedNameNode name, bool prefix, bool suffix) =>
        prefix || suffix || name.Parts.Count > 1;
}
