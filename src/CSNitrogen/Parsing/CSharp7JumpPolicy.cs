using System.Globalization;
using System.Numerics;
using CSNitrogen.Syntax;
using Nitrogen;

namespace CSNitrogen.Parsing;

internal sealed class CSharp7JumpPolicy(SyntaxTree tree, Version version, List<ParseIssue> issues)
{
    private HashSet<(int Scope, string Name)>? labels;

    internal void Check(int node)
    {
        var statement = tree.GetText(node);
        if (statement.IsEmpty || statement[^1] != ';') return;
        if (statement.StartsWith("break", StringComparison.Ordinal))
            CheckEnclosingTarget(node, allowLoop: true, "break");
        else if (statement.StartsWith("continue", StringComparison.Ordinal))
            CheckEnclosingTarget(node, allowLoop: true, "continue");
        else if (statement.StartsWith("goto", StringComparison.Ordinal))
        {
            int start = CSharpTrivia.SkipUnicode4(statement, "goto".Length);
            if (start < statement.Length)
                CheckGoto(node, statement[start..^1]);
        }
        else if (statement.StartsWith("throw", StringComparison.Ordinal) &&
                 CSharpTrivia.SkipUnicode4(statement, "throw".Length) == statement.Length - 1 &&
                 FindAncestor(node, "CatchClause") < 0)
        {
            issues.Add(new("CSN2092", "A bare throw requires a catch block in the same function.",
                tree.Span(node), IssueCategory.Syntax));
        }
    }

    private int CheckEnclosingTarget(int node, bool allowLoop, string keyword)
    {
        bool crossesFinally = false;
        for (int ancestor = tree.Parent(node); ancestor >= 0; ancestor = tree.Parent(ancestor))
        {
            string kind = Kind(ancestor);
            if (CSharp7RefPolicy.IsFunctionBoundary(kind)) break;
            if ((keyword != "continue" && kind == "SwitchStatement") || (allowLoop && IsLoop(kind)))
            {
                if (crossesFinally) FinallyError(node);
                return ancestor;
            }

            crossesFinally |= kind == "FinallyClause";
        }

        issues.Add(new("CSN2090", $"The {keyword} statement requires an enclosing target in the same function.",
            tree.Span(node), IssueCategory.Syntax));
        return SyntaxTree.NoNode;
    }

    private void CheckGoto(int node, ReadOnlySpan<char> operand)
    {
        bool isCase = StartsWithKeyword(operand, "case");
        bool isDefault = StartsWithKeyword(operand, "default");
        if (isCase || isDefault)
        {
            int target = CheckEnclosingTarget(node, allowLoop: false, "goto case or goto default");
            if (target >= 0 && !HasSwitchLabel(target, isCase, isCase ? operand["case".Length..] : default))
                issues.Add(new("CSN2093", "The enclosing switch has no matching unguarded case or default label.",
                    tree.Span(node), IssueCategory.Syntax));
            return;
        }

        if (FindAncestor(node, "FinallyClause") < 0) return;
        int end = 0;
        while (end < operand.Length && operand[end] != '/' && !UnicodePolicy.IsWhiteSpace(operand[end], version))
            end++;
        if (!UnicodePolicy.TryNormalize(operand[..end].ToString(), version, true, out string name)) return;

        labels ??= IndexLabels();
        bool crossedFinally = false;
        for (int ancestor = tree.Parent(node); ancestor >= 0; ancestor = tree.Parent(ancestor))
        {
            string kind = Kind(ancestor);
            if (CSharp7RefPolicy.IsFunctionBoundary(kind)) break;
            if (IsLabelScope(kind) && labels.Contains((ancestor, name)))
            {
                if (crossedFinally) FinallyError(node);
                return;
            }
            crossedFinally |= kind == "FinallyClause";
        }
    }

    private bool HasSwitchLabel(int node, bool isCase, ReadOnlySpan<char> operand)
    {
        BigInteger value = default;
        if (isCase && !TryDecimal(operand, out value)) return true;

        foreach (var section in SwitchStatementNode.Create(tree, node).Sections)
        foreach (var label in section.Labels)
        {
            var text = tree.GetText(label.Index);
            if (StartsWithKeyword(text, "default"))
            {
                if (!isCase) return true;
                continue;
            }

            if (!isCase || !SwitchLabelNode.Is(tree, label.Index) || HasPatternLabelChild(label.Index))
                continue;
            // Another unguarded expression might bind to the same constant.
            if (text.Length <= "case".Length || text[^1] != ':' ||
                !TryDecimal(text["case".Length..^1], out var constant) || constant == value)
                return true;
        }

        return false;
    }

    private bool HasPatternLabelChild(int label)
    {
        for (int slot = 0; slot < tree.ChildCount(label); slot++)
        {
            int child = tree.Child(label, slot);
            if (child >= 0 && Kind(child) is "GuardedConstantSwitchLabel" or "PatternSwitchLabel")
                return true;
        }
        return false;
    }

    private HashSet<(int Scope, string Name)> IndexLabels()
    {
        var result = new HashSet<(int Scope, string Name)>();
        for (int node = 0; node < tree.NodeCount; node++)
        {
            if (!LabeledStatementNode.Is(tree, node)) continue;
            var name = LabeledStatementNode.Create(tree, node).Name;
            if (name.Index < 0 || !UnicodePolicy.TryNormalize(tree.GetText(name.Index).ToString(), version, true, out string identity))
                continue;
            for (int ancestor = tree.Parent(node); ancestor >= 0; ancestor = tree.Parent(ancestor))
            {
                string kind = Kind(ancestor);
                if (CSharp7RefPolicy.IsFunctionBoundary(kind)) break;
                if (!IsLabelScope(kind)) continue;
                result.Add((ancestor, identity));
                break;
            }
        }
        return result;
    }

    private int FindAncestor(int node, string target)
    {
        for (int ancestor = tree.Parent(node); ancestor >= 0; ancestor = tree.Parent(ancestor))
        {
            string kind = Kind(ancestor);
            if (kind == target) return ancestor;
            if (CSharp7RefPolicy.IsFunctionBoundary(kind)) break;
        }
        return SyntaxTree.NoNode;
    }

    private bool StartsWithKeyword(ReadOnlySpan<char> text, string keyword) =>
        text.StartsWith(keyword, StringComparison.Ordinal) &&
        (text.Length == keyword.Length || (text[keyword.Length] != '\\' &&
            !char.IsSurrogate(text[keyword.Length]) && !UnicodePolicy.IsPart(text[keyword.Length], version)));

    private static bool TryDecimal(ReadOnlySpan<char> text, out BigInteger value) =>
        BigInteger.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

    private static bool IsLoop(string kind) =>
        kind is "WhileStatement" or "DoStatement" or "ForStatement" or "ForeachStatement" or
            "DeconstructingForeachStatement" or "ReferenceForeach";

    private static bool IsLabelScope(string kind) =>
        kind is "Block" or "SwitchStatement" or "TopLevelStatementSequence";

    private string Kind(int node) => tree.Language!.GetKindName(tree.Kind(node));

    private void FinallyError(int node) =>
        issues.Add(new("CSN2091", "A jump statement cannot leave a finally block.", tree.Span(node), IssueCategory.Syntax));
}
