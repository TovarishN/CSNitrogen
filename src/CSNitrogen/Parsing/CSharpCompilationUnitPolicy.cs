using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

/// <summary>Source-local checks for compilation-unit placement and global attributes.</summary>
internal static class CSharpCompilationUnitPolicy
{
    internal static IReadOnlyList<ParseIssue> Check(SyntaxTree tree, Version version)
    {
        var issues = new List<ParseIssue>();
        bool hasRequiredMembers = version.Major >= 11 &&
            tree.Language!.Modules.Any(module => module.Name == "CSharp.RequiredMembers");
        bool hasScopedDeclarations = version.Major >= 11 && CSharp11ScopedPolicy.IsEnabled(tree);
        bool hasUsingTypeAliases = version.Major >= 12 &&
            tree.Language!.Modules.Any(module => module.Name == "CSharp.UsingTypeAliases");
        bool hasClosedHierarchies = version.Major >= 15 &&
            tree.Language!.Modules.Any(module => module.Name == "CSharp.ClosedHierarchies");
        if (CompilationUnitNode.Is(tree, tree.Root) && tree.ChildCount(tree.Root) >= 5)
            CheckRootMembers(CompilationUnitNode.Create(tree, tree.Root));
        for (int index = 0; index < tree.NodeCount; index++)
        {
            if (version.Major >= 11 && UsingDirectiveNode.Is(tree, index) && tree.ChildCount(index) >= 7)
            {
                var directive = UsingDirectiveNode.Create(tree, index);
                if (directive.Alias.HasValue && tree.ChildCount(directive.Alias.Value.Index) > 0)
                    CheckAliasName(tree.Child(directive.Alias.Value.Index, 0));
                if (hasUsingTypeAliases && (directive.Alias.HasValue || directive.Static.HasValue)
                    && directive.NameExtension.HasValue)
                    CheckUnsafeTarget(directive.NameExtension.Value.Index);
            }
            if (UsingTypeAliasUsingDirectiveItem.Is(tree, index) && tree.ChildCount(index) >= 6)
                CheckTypeAlias(UsingTypeAliasUsingDirectiveItem.Create(tree, index));

            // NamespaceMemberBody is transparent: a namespace member slot holds the
            // namespace or type alternative directly. Inspect only type alternatives
            // under a namespace member slot: nested class members and method/
            // parameter/accessor attributes keep their applicability semantics.
            // The kind checks come first: they are cheap, and most nodes fail them.
            bool type = ClassTypeDeclarationTypeDeclaration.Is(tree, index)
                || StructTypeDeclarationTypeDeclaration.Is(tree, index)
                || InterfaceTypeDeclarationTypeDeclaration.Is(tree, index)
                || EnumTypeDeclarationTypeDeclaration.Is(tree, index)
                || DelegateTypeDeclarationTypeDeclaration.Is(tree, index)
                || NamedBaseEnumTypeDeclarationTypeDeclaration.Is(tree, index)
                || RecordTypeDeclarationTypeDeclaration.Is(tree, index)
                || UnionTypeDeclarationTypeDeclaration.Is(tree, index);
            if (!type || tree.ChildCount(index) == 0) continue;
            int parent = tree.Parent(index);
            while (parent >= 0 && tree.Kind(parent) is SyntaxKinds.List or SyntaxKinds.Ambiguous) parent = tree.Parent(parent);
            if (parent < 0 || !(CompilationUnitNode.Is(tree, parent) || NamespaceDeclarationNode.Is(tree, parent)
                || FileScopedNamespaceDeclarationNode.Is(tree, parent))) continue;
            int declaration = tree.Child(index, 0);
            if (declaration == SyntaxTree.NoNode || tree.ChildCount(declaration) == 0) continue; // recovered/missing declaration
            if (ClassDeclarationNode.Is(tree, declaration)) CheckSections(SyntaxView.Cast<ClassDeclarationNode>(tree, declaration).Attributes);
            else if (RecordDeclarationNode.Is(tree, declaration)) CheckSections(RecordDeclarationNode.Create(tree, declaration).Attributes);
            else if (UnionDeclarationNode.Is(tree, declaration)) CheckSections(UnionDeclarationNode.Create(tree, declaration).Attributes);
            else if (StructDeclarationNode.Is(tree, declaration)) CheckSections(SyntaxView.Cast<StructDeclarationNode>(tree, declaration).Attributes);
            else if (InterfaceDeclarationNode.Is(tree, declaration)) CheckSections(SyntaxView.Cast<InterfaceDeclarationNode>(tree, declaration).Attributes);
            else if (EnumDeclarationNode.Is(tree, declaration)) CheckSections(SyntaxView.Cast<EnumDeclarationNode>(tree, declaration).Attributes);
            else if (DelegateDeclarationNode.Is(tree, declaration)) CheckSections(SyntaxView.Cast<DelegateDeclarationNode>(tree, declaration).Attributes);
            else if (NamedBaseEnumDeclarationNode.Is(tree, declaration)) CheckSections(SyntaxView.Cast<NamedBaseEnumDeclarationNode>(tree, declaration).Attributes);
        }
        return issues.AsReadOnly();

        void CheckAliasName(int name)
        {
            if (name < 0) return;
            var spelling = tree.GetText(name);
            if (spelling.SequenceEqual("file")
                || (hasRequiredMembers && spelling.SequenceEqual("required"))
                || (hasScopedDeclarations && spelling.SequenceEqual("scoped"))
                || (hasClosedHierarchies && spelling.SequenceEqual("closed")))
                issues.Add(new("CSN2012", $"A using alias cannot be named {spelling.ToString()} unless the identifier is escaped.",
                    tree.Span(name), IssueCategory.Syntax));
        }

        void CheckTypeAlias(UsingTypeAliasUsingDirectiveItem alias)
        {
            CheckAliasName(alias.Alias.Index);
            int target = alias.Target.Index;
            if (target < 0) return;
            if (CSharp8NullablePolicy.IsAnnotatedReference(tree, target))
                issues.Add(new("CSN2012", "A using alias cannot target a nullable reference type.",
                    tree.Span(target), IssueCategory.Syntax));
            if (!alias.Unsafe.HasValue) CheckUnsafeTarget(target);
        }

        void CheckUnsafeTarget(int target)
        {
            if (ContainsPointer(target))
                issues.Add(new("CSN2012", "A using directive containing a pointer type requires unsafe.",
                    tree.Span(target), IssueCategory.Syntax));
        }

        bool ContainsPointer(int target)
        {
            var pending = new Stack<int>();
            pending.Push(target);
            while (pending.TryPop(out int node))
            {
                if (PointerTypeNameTypeBase.Is(tree, node) || VoidPointerTypeNameTypeBase.Is(tree, node)
                    || FunctionPointerTypeNameTypeBase.Is(tree, node))
                    return true;

                for (int i = 0; i < tree.ChildCount(node); i++)
                {
                    int child = tree.Child(node, i);
                    if (child >= 0) pending.Push(child);
                }
            }

            return false;
        }

        void CheckSections(SyntaxList<AttributeSectionNode> sections)
        {
            foreach (var section in sections)
            {
                if (tree.ChildCount(section.Index) < 5 || !section.Target.HasValue) continue;
                var targetGroup = section.Target.Value;
                if (targetGroup.ChildCount == 0) continue;
                var target = targetGroup.Child(0);
                if (UnicodePolicy.TryNormalize(target.ToString(), version, true, out string name)
                    && name is "assembly" or "module")
                    issues.Add(new("CSN2012", "Global assembly/module attributes must appear at compilation-unit scope before namespace and type declarations.",
                        target.Span, IssueCategory.Syntax));
            }
        }

        void CheckRootMembers(CompilationUnitNode unit)
        {
            bool sawDeclaration = false;
            foreach (var member in unit.Members)
            {
                if (member.Index < 0) continue;
                if (unit.Members.Count > 1 && FileScopedNamespaceMemberNamespaceMember.Is(tree, member.Index))
                {
                    var declaration = FileScopedNamespaceMemberNamespaceMember.Create(tree, member.Index).Declaration;
                    issues.Add(new("CSN2012", "A file-scoped namespace must be the only compilation-unit member.",
                        declaration.Name.Span, IssueCategory.Syntax));
                }
                if (!TopLevelStatementSequenceNamespaceMember.Is(tree, member.Index))
                {
                    sawDeclaration = true;
                    continue;
                }

                var sequence = TopLevelStatementSequenceNamespaceMember.Create(tree, member.Index);
                if (sawDeclaration)
                {
                    issues.Add(new("CSN2012", "Top-level statements must precede namespace and type declarations.",
                        sequence.Span, IssueCategory.Syntax));
                    continue;
                }

                bool onlyEmpty = sequence.Statements.Count > 0;
                foreach (var statement in sequence.Statements)
                {
                    onlyEmpty &= statement.Index >= 0 && tree.GetText(statement.Index).SequenceEqual(";");
                    if (AttributedLocalFunctionStatementStatement.Is(tree, statement.Index))
                        CheckSections(AttributedLocalFunctionStatementStatement.Create(tree, statement.Index).Attributes);
                }
                if (onlyEmpty)
                    issues.Add(new("CSN2012", "At least one top-level statement must be non-empty.",
                        sequence.Span, IssueCategory.Syntax));

                if (version.Major < 13)
                    CSharp7RefPolicy.CheckRefLocalsInAsyncTopLevelStatements(tree, sequence.Index, issues);
            }
        }
    }
}
