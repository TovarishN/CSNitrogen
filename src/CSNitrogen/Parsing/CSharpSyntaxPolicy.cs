using System.Globalization;
using Nitrogen;
using CSNitrogen.Syntax;
namespace CSNitrogen.Parsing;
/// <summary>Restrictions depending only on generated syntax and explicit supported feature scope.</summary>
public static class CSharpSyntaxPolicy
{
    public static IReadOnlyList<ParseIssue> Check(SyntaxTree tree,Version? version=null)
    {
        ArgumentNullException.ThrowIfNull(tree);version??=new(1,0);var issues=new List<ParseIssue>();
        CSharp7JumpPolicy? jumpPolicy = null;
        var iteratorIssues = new List<ParseIssue>();
        HashSet<int>? safeIteratorBodies = version.Major >= 13 ? new() : null;
        if (version.Major >= 2) CheckIterators(tree, version, iteratorIssues, safeIteratorBodies);
        issues.AddRange(UnicodePolicy.Check(tree,version));
        issues.AddRange(CSharp3ExpressionPolicy.Check(tree,version));
        issues.AddRange(CSharp3DeclarationPolicy.Check(tree,version));
        issues.AddRange(CSharp4ContextPolicy.Check(tree,version));
        issues.AddRange(CSharp5ContextPolicy.Check(tree,version,safeIteratorBodies));
        issues.AddRange(CSharp6ContextPolicy.Check(tree,version));
        issues.AddRange(CSharpAttributePolicy.Check(tree,version));
        issues.AddRange(CSharpCompilationUnitPolicy.Check(tree,version));
        issues.AddRange(CSharpDeclarationPolicy.Check(tree,version));
        CSharp11ScopedPolicy.Check(tree,version,issues);
        CSharp11RawStringPolicy.Check(tree,version,issues);
        issues.AddRange(iteratorIssues);
        string Kind(int n)=>tree.Language!.GetKindName(tree.Kind(n));
        string Text(int n){var span=tree.Span(n);return tree.Text.Substring(span.Start,span.Length);}
        void Later(int n,int minimum,string feature)=>issues.Add(new("CSN2003",
            version<new Version(minimum,0)?$"{feature} requires C# {minimum}.":$"{feature} is not implemented in this composition.",
            tree.Span(n),version<new Version(minimum,0)?IssueCategory.UnavailableFeature:IssueCategory.UnsupportedCoverage));
        bool IsUnaryOperand(int node, string kind) => IsPrimaryKind(kind, version) ||
            IsPrefixUnaryKind(kind) || (version.Major >= 5 && kind == "AwaitExpression") ||
            CSharp6ContextPolicy.SanctionedAmbiguity(tree, node);
        void PatternError(int node, string message) =>
            issues.Add(new("CSN2075", message, tree.Span(node), IssueCategory.Syntax));
        void CheckRangeOrIndexOperand(int node, string message)
        {
            if (node >= 0 && !IsUnaryOperand(node, Kind(node)))
                issues.Add(new("CSN2076", message, tree.Span(node), IssueCategory.Syntax));
        }
        void CheckBaseType(TypeReferenceNode type)
        {
            if (CSharp8NullablePolicy.IsAnnotatedReference(tree, type.Index))
                issues.Add(new("CSN2077", "A base list cannot name an annotated reference type directly.",
                    type.Span, IssueCategory.Syntax));
            else if (type.Index >= 0 && tree.GetText(type.Index).StartsWith("(", StringComparison.Ordinal))
                issues.Add(new("CSN2073", "A base list cannot name a tuple type directly.",
                    type.Span, IssueCategory.Syntax));
        }
        bool EndsUtf8Literal(int node)
        {
            if (Kind(node) is "Utf8RegularString" or "Utf8VerbatimString")
                return true;
            int parent = tree.Parent(node);
            return parent >= 0 && Utf8RawStringExpressionExpression.Is(tree, parent) &&
                Utf8RawStringExpressionExpression.Create(tree, parent).Suffix.Index == node;
        }
        int previous=-1;
        Dictionary<int,bool>? refIteratorOwners=null;
        for(int n=0;n<tree.NodeCount;n++)
        {
            string kind=Kind(n);
            if(tree.ChildCount(n)==0 && tree.Span(n).Length>0)
            {
                if(previous>=0)
                {
                    var before=tree.Span(previous);var current=tree.Span(n);
                    if(before.Start+before.Length==current.Start && IsIdentifierPartAt(tree.Text,before.Start+before.Length-1,version) &&
                        (IsIdentifierPartAt(tree.Text,current.Start,version) || tree.Text[current.Start]=='\\') &&
                        !EndsUtf8Literal(previous))
                        issues.Add(new("CSN2002","Adjacent word tokens must be separated; Unicode escapes do not form keyword boundaries.",current,IssueCategory.Syntax));
                }
                previous=n;
            }
            if (kind == "ThrowExpression") CSharp7ThrowExpressionPolicy.Check(tree, n, issues);
            if (kind == "UnaryExpression" && tree.ChildCount(n) >= 2)
            {
                var unary = UnaryExpressionExpression.Create(tree, n);
                if (unary.Operator.Index >= 0 && Text(unary.Operator.Index) is ("++" or "--") &&
                    ConditionalAccessTarget(tree, unary.Value.Index))
                    issues.Add(new("CSN2015", "Increment and decrement require a target without conditional access.",
                        unary.Value.Span, IssueCategory.Syntax));
            }
            if (kind == "NullForgivingExpression" && tree.ChildCount(n) >= 2)
            {
                var suppression = NullForgivingExpressionExpression.Create(tree, n);
                int target = CSharp8NullablePolicy.WithoutParentheses(tree, suppression.Value.Index);
                if (suppression.Operator.Index >= 0 && NullForgivingExpressionExpression.Is(tree, target))
                    issues.Add(new("CSN2077", "The null-forgiving operator cannot be applied twice to the same expression.",
                        tree.Span(suppression.Operator.Index), IssueCategory.Syntax));
            }
            if (kind is ("AnnotatedSizedArrayExpression" or "AnnotatedInitializedArrayExpression") && tree.ChildCount(n) >= 3)
            {
                bool sized = kind == "AnnotatedSizedArrayExpression";
                var arrayType = sized
                    ? AnnotatedSizedArrayExpressionExpression.Create(tree, n).Element
                    : AnnotatedInitializedArrayExpressionExpression.Create(tree, n).Type;
                if (arrayType.Index >= 0 && sized != CSharp8NullablePolicy.LastRankIsAnnotated(tree, arrayType))
                    issues.Add(new("CSN2077", "An allocated array rank cannot be annotated and must precede any further unannotated ranks.",
                        arrayType.Span, IssueCategory.Syntax));
                int parent = tree.Parent(n);
                if (sized && parent >= 0 && NullConditionalElementAccessExpression.Is(tree, parent) &&
                    NullConditionalElementAccessExpression.Create(tree, parent).Target.Index == n &&
                    !AnnotatedSizedArrayExpressionExpression.Create(tree, n).Initializer.HasValue)
                    issues.Add(new("CSN2005", "Parenthesize a sized array creation before conditional element access.",
                        tree.Span(parent), IssueCategory.Syntax));
            }
            if (kind is ("SwitchExpression" or "WithExpression") && tree.ChildCount(n) > 0)
            {
                bool isSwitch = kind == "SwitchExpression";
                int governing = isSwitch ? SwitchExpressionExpression.Create(tree, n).Governing.Index
                    : WithExpressionExpression.Create(tree, n).Receiver.Index;
                if (governing >= 0)
                {
                    string governingKind = Kind(governing);
                    // Roslyn keeps an as expression as the receiver and reports a precedence warning.
                    bool acceptsAsReceiver = !isSwitch && governingKind == "AsExpression";
                    if (!acceptsAsReceiver && governingKind is not ("SwitchExpression" or "WithExpression") &&
                        !IsRangeKind(governingKind) && !IsUnaryOperand(governing, governingKind))
                        issues.Add(new("CSN2078", isSwitch ? "Parenthesize the governing expression before switch." : "Parenthesize the receiver before with.",
                            tree.Span(governing), IssueCategory.Syntax));
                }
                int parent = tree.Parent(n);
                if (parent >= 0 && Kind(parent) is ("NullConditionalAccess" or "NullConditionalElementAccess") &&
                    tree.Child(parent, 0) == n)
                    issues.Add(new("CSN2078", isSwitch ? "Parenthesize a switch expression before conditional access." : "Parenthesize a with expression before conditional access.",
                        tree.Span(n), IssueCategory.Syntax));
            }
            if (kind == "SwitchExpressionArm" && tree.ChildCount(n) >= 2)
            {
                var guard = SwitchExpressionArmNode.Create(tree, n).Guard;
                if (guard.HasValue && tree.ChildCount(guard.Value.Index) >= 2)
                {
                    var condition = guard.Value.Condition;
                    if (condition.Index >= 0)
                    {
                        string guardKind = Kind(condition.Index);
                        if (IsAssignmentKind(guardKind) || guardKind is ("ConditionalExpression" or "ConditionalExpressionWithElementAccess" or
                            "RefConditionalExpression" or "QueryExpression" or "LambdaExpression" or "StaticLambdaExpression"))
                            issues.Add(new("CSN2078", "Parenthesize this expression in a switch arm guard.",
                                condition.Span, IssueCategory.Syntax));
                    }
                }
            }
            if (kind == "IndexFromEndExpression")
                CheckRangeOrIndexOperand(IndexFromEndExpressionExpression.Create(tree, n).Value.Index,
                    "A from-end index requires a unary operand.");
            if (IsRangeKind(kind))
            {
                const string endpointMessage = "A range endpoint must be a unary expression.";
                switch (kind)
                {
                    case "RangeExpression":
                        var range = RangeExpressionExpression.Create(tree, n);
                        CheckRangeStart(range.Start.Index);
                        CheckRangeOrIndexOperand(range.End.Index, endpointMessage);
                        break;
                    case "RangeFromExpression":
                        CheckRangeStart(RangeFromExpressionExpression.Create(tree, n).Start.Index);
                        break;
                    case "RangeToExpression":
                        CheckRangeOrIndexOperand(RangeToExpressionExpression.Create(tree, n).End.Index, endpointMessage);
                        break;
                }

                void CheckRangeStart(int start)
                {
                    // A completed with expression may precede the range operator with a compiler warning.
                    if (start >= 0 && Kind(start) != "WithExpression")
                        CheckRangeOrIndexOperand(start, endpointMessage);
                }

                int parent = tree.Parent(n);
                if (parent >= 0)
                {
                    string parentKind = Kind(parent);
                    if (parentKind == "AwaitExpression" ||
                        (parentKind != "IndexFromEndExpression" && IsPrefixUnaryKind(parentKind)))
                        issues.Add(new("CSN2076", "Parenthesize a range used as a unary operand.",
                            tree.Span(n), IssueCategory.Syntax));
                    if (parentKind is ("NullConditionalAccess" or "NullConditionalElementAccess") &&
                        tree.Child(parent, 0) == n)
                        issues.Add(new("CSN2076", "Parenthesize a range used as a conditional-access receiver.",
                            tree.Span(n), IssueCategory.Syntax));
                }
            }
            if (version.Major is >= 8 and < 11 && kind == "InterpolatedRegularString")
            {
                int newline = tree.GetText(n).IndexOfAny("\r\n\u0085\u2028\u2029");
                if (newline >= 0)
                    issues.Add(new("CSN2003", "Newlines in regular string interpolation holes require C# 11.",
                        new(tree.Span(n).Start + newline, 1), IssueCategory.UnavailableFeature));
            }
            if (version.Major >= 7 && kind is ("DeclarationPattern" or "IsConstantPatternExpression" or "GuardedConstantSwitchLabel" or "SwitchLabel" or
                "PropertyPattern" or "PositionalPattern" or "ConstantSubpattern" or "DesignationFreeTypePattern" or "IncompleteNotPattern"))
            {
                string? error = CSharp7PatternPolicy.Check(tree, n, kind, version);
                if (error is not null) PatternError(n, error);
            }
            if (kind is "ListPatternElements" or "SlicePattern")
                CSharp7PatternPolicy.CheckSlices(tree, n, kind, PatternError);
            if (version.Major == 7 && version.Minor < 3 && kind == "Argument" && CSharp7OutVariablePolicy.RequiresCSharp73(tree, n))
                issues.Add(UnavailableFeature("An out variable declaration in this initializer or query clause requires C# 7.3.",
                    tree.Span(n)));
            if (version is { Major: 7, Minor: 3 } && kind == "UsingStatement" && tree.ChildCount(n) >= 3)
            {
                int resource = UsingStatementNode.Create(tree, n).Resource.Index;
                if (VariableDeclarationNode.Is(tree, resource) && tree.ChildCount(resource) >= 2)
                {
                    foreach (var variable in VariableDeclarationNode.Create(tree, resource).Variables)
                    {
                        if (variable.Index < 0 || variable.IsMissing || variable.IsSkipped || tree.ChildCount(variable.Index) < 2)
                            continue;
                        var name = variable.Name;
                        if (!variable.Initializer.HasValue && name.Index >= 0 && !name.IsMissing)
                            issues.Add(new("CSN2094", "A variable declared in a using statement requires an initializer.",
                                name.Span, IssueCategory.Syntax));
                    }
                }
            }
            if (version is { Major: 7, Minor: 3 } && kind == "JumpStatement")
                (jumpPolicy ??= new CSharp7JumpPolicy(tree, version, issues)).Check(n);
            bool inputParameter = kind == "FixedParameter" && version >= new Version(7, 2) && CSharp7RefPolicy.IsInputParameter(tree, n);
            bool restrictedRefLocal = version.Major is >= 7 and < 13 && CSharp7RefPolicy.IsRefLocal(kind);
            bool restrictedScopedValueLocal = version.Major is >= 11 and < 13 &&
                CSharp11ScopedPolicy.IsScopedValueLocal(tree, n, kind);
            if (inputParameter || restrictedRefLocal || restrictedScopedValueLocal || version.Major >= 7 && kind is ("RefReturnStatement" or "RefLambdaBody" or "JumpStatement" or
                "ExpressionClause" or "MethodDeclaration" or "Accessor" or "InterfaceAccessor" or
                "LambdaExpression" or "StaticLambdaExpression"))
            {
                if (inputParameter || restrictedRefLocal) refIteratorOwners ??= new();
                CSharp7RefPolicy.Check(tree, n, kind, issues, refIteratorOwners, restrictedScopedValueLocal, version);
            }
            if (MixedAssignmentElementNode.Is(tree, n) && tree.ChildCount(n) > 0)
            {
                var mixedTarget = MixedAssignmentElementNode.Create(tree, n).Value;
                if (ConditionalAccessTarget(tree, mixedTarget.Index))
                    issues.Add(new("CSN2074", "A deconstruction target cannot write through conditional access.",
                        mixedTarget.Span, IssueCategory.Syntax));
                else if (mixedTarget.Index >= 0 &&
                    CSharp7DeconstructionPolicy.CheckTarget(tree, mixedTarget.Index, directAssignmentTarget: false) is string error)
                    issues.Add(new("CSN2074", error, mixedTarget.Span, IssueCategory.Syntax));
            }
            if(IsAssignmentKind(kind) && kind != "ConditionalAccessAssignment" && tree.ChildCount(n)>=3)
            {
                bool valueAssignment=kind=="AssignmentExpression";
                var assignment=valueAssignment?AssignmentExpressionExpression.Create(tree,n):default;
                var target = kind switch
                {
                    "AssignmentExpression" => assignment.Target,
                    "RefAssignmentExpression" => RefAssignmentExpressionExpression.Create(tree, n).Target,
                    "UnsignedRightShiftAssignmentExpression" => UnsignedRightShiftAssignmentExpressionExpression.Create(tree, n).Target,
                    _ => NullCoalescingAssignmentExpressionExpression.Create(tree, n).Target
                };
                if(target.Index<0)continue;
                if (version.Major >= 6 && ConditionalAccessTarget(tree, target.Index))
                {
                    if (version.Major < 14 && kind != "RefAssignmentExpression" &&
                        Kind(target.Index) is not ("ParenthesizedExpression" or "TupleExpression"))
                        Later(target.Index, 14, "Null-conditional assignment");
                    else
                        issues.Add(new("CSN2013", "This assignment cannot write through conditional access.",
                            target.Span, IssueCategory.Syntax));
                }
                bool simpleAssignment=valueAssignment&&assignment.Operator.Index>=0&&tree.GetText(assignment.Operator.Index).SequenceEqual("=");
                string targetKind = Kind(target.Index);
                if (NullForgivingExpressionExpression.Is(tree, CSharp8NullablePolicy.WithoutParentheses(tree, target.Index)))
                    issues.Add(new("CSN2077", "The null-forgiving operator cannot be applied to an assignment target.",
                        target.Span, IssueCategory.Syntax));
                bool unary = (targetKind != "TupleExpression" || simpleAssignment) &&
                    IsUnaryOperand(target.Index, targetKind);
                if(!unary)issues.Add(new("CSN2013","An assignment target must be a unary expression; writability is a separate semantic check.",tree.Span(target.Index),IssueCategory.Syntax));
                if (version.Major >= 7 && CSharp7DeconstructionPolicy.CheckTarget(tree, target.Index) is string deconstructionError)
                    issues.Add(new("CSN2074", deconstructionError, target.Span, IssueCategory.Syntax));
                if (version.Major < 7 && simpleAssignment && CSharp7DeconstructionPolicy.IsImplicitDeclaration(tree, target.Index))
                    Later(target.Index, 7, "Deconstruction declarations");
            }
            if (version.Major >= 7 && kind is ("ObjectCreationExpression" or "InitializedObjectExpression"))
            {
                int type = kind == "ObjectCreationExpression"
                    ? ObjectCreationExpressionExpression.Create(tree, n).Type.Index
                    : InitializedObjectExpressionExpression.Create(tree, n).Type.Index;
                if (CSharp8NullablePolicy.IsAnnotatedReference(tree, type))
                    issues.Add(new("CSN2077", "An object creation expression cannot construct a nullable reference type.",
                        tree.Span(type), IssueCategory.Syntax));
                if (type >= 0 && Kind(type) == "TupleTypeName")
                    issues.Add(new("CSN2073", "An object creation expression cannot construct a tuple type directly.",
                        tree.Span(type), IssueCategory.Syntax));
            }
            if (kind == "TypeOfExpression" && tree.ChildCount(n) >= 3)
            {
                int type = TypeOfExpressionExpression.Create(tree, n).Type.Index;
                if (CSharp8NullablePolicy.IsAnnotatedReference(tree, type))
                    issues.Add(new("CSN2077", "A typeof expression cannot use an annotated reference type directly.",
                        tree.Span(type), IssueCategory.Syntax));
            }
            if (kind is ("IsExpression" or "AsExpression") && tree.ChildCount(n) >= 3)
            {
                var type = kind == "IsExpression"
                    ? IsExpressionExpression.Create(tree, n).Type
                    : AsExpressionExpression.Create(tree, n).Type;
                int operand = type.Index >= 0 && tree.ChildCount(type.Index) > 0 ? type.Value.Index : SyntaxTree.NoNode;
                if (CSharp8NullablePolicy.IsAnnotatedReference(tree, operand))
                    issues.Add(new("CSN2077", "An is or as expression cannot use an annotated reference type directly.",
                        tree.Span(operand), IssueCategory.Syntax));
            }
            if (version.Major >= 7 && kind == "IsExpression")
            {
                var typeOperand = IsExpressionExpression.Create(tree, n).Type;
                int operand = typeOperand.Index >= 0 ? typeOperand.Value.Index : SyntaxTree.NoNode;
                if (operand >= 0 && tree.GetText(operand).StartsWith("(", StringComparison.Ordinal))
                {
                    bool tupleArray = SyntaxView.TryCast<TypeSyntaxTypeReference>(tree, operand, out var type) &&
                        type.Ranks.Count > 0 && type.Element.Index >= 0 && Kind(type.Element.Index) == "TupleTypeName";
                    tupleArray |= CSharp8NullablePolicy.IsAnnotatedArray(tree, operand);
                    if (!tupleArray)
                        issues.Add(new("CSN2073", "An is expression cannot use a tuple type directly.",
                            tree.Span(operand), IssueCategory.Syntax));
                }
            }
            if (version.Major >= 7 && kind == "Bases")
            {
                foreach (var type in BasesNode.Create(tree, n).Types)
                    CheckBaseType(type);
            }
            if (kind == "PrimaryBaseCall" && tree.ChildCount(n) >= 4)
            {
                var baseCall = PrimaryBaseCallNode.Create(tree, n);
                CheckBaseType(baseCall.Type);
                if (baseCall.Interfaces.HasValue && tree.ChildCount(baseCall.Interfaces.Value.Index) >= 2)
                    foreach (var type in baseCall.Interfaces.Value.Types)
                        CheckBaseType(type);
            }
            if(tree.ChildCount(n)>0 && kind is "MultiplyExpression" or "DivideExpression" or "RemainderExpression" or
                "AddExpression" or "SubtractExpression" or "ShiftLeftExpression" or "ShiftRightExpression" or "UnsignedRightShiftExpression")
            {
                var left=kind switch
                {
                    "MultiplyExpression" => SyntaxView.Cast<MultiplyExpressionExpression>(tree,n).Left,
                    "DivideExpression" => SyntaxView.Cast<DivideExpressionExpression>(tree,n).Left,
                    "RemainderExpression" => SyntaxView.Cast<RemainderExpressionExpression>(tree,n).Left,
                    "AddExpression" => SyntaxView.Cast<AddExpressionExpression>(tree,n).Left,
                    "SubtractExpression" => SyntaxView.Cast<SubtractExpressionExpression>(tree,n).Left,
                    "ShiftLeftExpression" => SyntaxView.Cast<ShiftLeftExpressionExpression>(tree,n).Left,
                    "ShiftRightExpression" => SyntaxView.Cast<ShiftRightExpressionExpression>(tree,n).Left,
                    _ => UnsignedRightShiftExpressionExpression.Create(tree, n).Left
                };
                if(Kind(left.Index) is "IsExpression" or "AsExpression" or "IsPatternExpression" or "IsConstantPatternExpression" or "IsRecursivePatternExpression")
                    issues.Add(new("CSN2016","A type-operator result requires parentheses before an operator at this tighter precedence.",tree.Span(n),IssueCategory.Syntax));
            }
            if(tree.ChildCount(n)>0 && kind is "MemberExpression" or "InvocationExpression" or "ElementExpression" or "NamedElementExpression" or "MixedNamedElementExpression" or "InElementExpression" or
                "PostfixIncrementExpression" or "PostfixDecrementExpression" or "PointerMemberExpression" or "GenericPointerMemberExpression" or "GenericMemberExpression" or "NullForgivingExpression")
            {
                // A Pratt type operand (is/as) is not an expression recursion and can
                // leave a following suffix for the outer loop. Such a suffix still
                // requires the primary-expression category specified by the grammar.
                var target=kind switch
                {
                    "MemberExpression" => SyntaxView.Cast<MemberExpressionExpression>(tree,n).Target,
                    "InvocationExpression" => SyntaxView.Cast<InvocationExpressionExpression>(tree,n).Target,
                    "ElementExpression" => SyntaxView.Cast<ElementExpressionExpression>(tree,n).Target,
                    "NamedElementExpression" => SyntaxView.Cast<NamedElementExpressionExpression>(tree,n).Target,
                    "MixedNamedElementExpression" => SyntaxView.Cast<MixedNamedElementExpressionExpression>(tree,n).Target,
                    "InElementExpression" => SyntaxView.Cast<InElementExpressionExpression>(tree,n).Target,
                    "PostfixIncrementExpression" => SyntaxView.Cast<PostfixIncrementExpressionExpression>(tree,n).Value,
                    "PostfixDecrementExpression" => SyntaxView.Cast<PostfixDecrementExpressionExpression>(tree,n).Value,
                    "GenericMemberExpression" => SyntaxView.Cast<GenericMemberExpressionExpression>(tree,n).Target,
                    "NullForgivingExpression" => NullForgivingExpressionExpression.Create(tree,n).Value,
                    "GenericPointerMemberExpression" => SyntaxView.Cast<GenericPointerMemberExpressionExpression>(tree,n).Target,
                    _ => SyntaxView.Cast<PointerMemberExpressionExpression>(tree,n).Target
                };
                if (kind is ("PostfixIncrementExpression" or "PostfixDecrementExpression") &&
                    ConditionalAccessTarget(tree, target.Index))
                    issues.Add(new("CSN2015", "Increment and decrement require a target without conditional access.",
                        target.Span, IssueCategory.Syntax));
                if(!IsPrimaryKind(Kind(target.Index), version)&&!CSharp6ContextPolicy.SanctionedAmbiguity(tree,target.Index))issues.Add(new("CSN2015","A primary suffix requires a primary expression target; parenthesize a type-operator result.",tree.Span(n),IssueCategory.Syntax));
                if (kind is ("ElementExpression" or "NamedElementExpression" or "MixedNamedElementExpression" or "InElementExpression") &&
                    (Kind(target.Index) is ("SizedArrayExpression" or "InitializedArrayExpression" or "ImplicitArrayExpression") ||
                        AnnotatedSizedArrayExpressionExpression.Is(tree, target.Index) &&
                        !AnnotatedSizedArrayExpressionExpression.Create(tree, target.Index).Initializer.HasValue))
                    issues.Add(new("CSN2005","Direct array creation requires parentheses before element access.",tree.Span(n),IssueCategory.Syntax));
            }
            if(kind is ("SwitchStatement" or "TupleSwitchStatement") && tree.ChildCount(n)>=5)
            {
                bool sawDefault=false;
                var sections = kind == "SwitchStatement"
                    ? SwitchStatementNode.Create(tree, n).Sections
                    : TupleSwitchStatementEmbeddedStatementExtension.Create(tree, n).Sections;
                foreach(var section in sections)
                    if(tree.ChildCount(section.Index)>0)
                        foreach(var label in section.Labels)
                            if(tree.ChildCount(label.Index)>0)
                            {
                                int payload=tree.Child(label.Index,0);
                                if(payload==SyntaxTree.NoNode)continue;
                                int keyword=Kind(payload)=="Group" && tree.ChildCount(payload)>0?tree.Child(payload,0):payload;
                                if(keyword==SyntaxTree.NoNode)continue;
                                if(Text(keyword)!="default")continue;
                                if(sawDefault)issues.Add(new("CSN2006","A switch statement permits only one default label.",tree.Span(keyword),IssueCategory.Syntax));
                                sawDefault=true;
                            }
            }
            if (IsStackAllocation(kind) && CSharpStackAllocationPolicy.GetError(tree, n, version) is string allocationError)
                issues.Add(new("CSN2004", allocationError, tree.Span(n), IssueCategory.Syntax));
            if(kind=="ClassDeclaration")
            {
                var declaration=SyntaxView.Cast<ClassDeclarationNode>(tree,n);
                foreach(var modifier in declaration.Modifiers)if(Text(modifier.Index)=="static" && version<new Version(2,0))Later(n,2,"Static classes");
            }
            if(kind=="PropertyDeclaration")
            {
                var property=SyntaxView.Cast<PropertyDeclarationNode>(tree,n);
                bool allSemicolons=property.Accessors.Count>0;
                foreach(var accessor in property.Accessors)allSemicolons &= Text(accessor.Body.Index).Trim()==";";
                if(allSemicolons)
                {
                    bool abstractOrExtern=false;
                    for(int parent=tree.Parent(n);parent>=0;parent=tree.Parent(parent))
                    {
                        if(Kind(parent)!="MemberDeclaration")continue;
                        var member=SyntaxView.Cast<MemberDeclarationNode>(tree,parent);
                        foreach(var modifier in member.Modifiers)abstractOrExtern |= Text(modifier.Index) is "abstract" or "extern";
                        break;
                    }
                    if(!abstractOrExtern && version.Major<3)Later(n,3,"Automatically implemented properties");
                }
            }
            if(kind!="StatementExpression"||tree.ChildCount(n)==0)continue;
            int value=tree.Child(n,0);string expression=Kind(value);
            bool allowed=IsAssignmentKind(expression) || expression is "InvocationExpression" or "InitializedObjectExpression" or
                "ObjectCreationExpression" or "TargetTypedNewExpression" or "PostfixIncrementExpression" or "PostfixDecrementExpression";
            allowed |= version.Major>=5&&expression=="AwaitExpression";
            allowed |= CSharp6ContextPolicy.SanctionedAmbiguity(tree,value);
            if(expression=="UnaryExpression")
            {string text=Text(value).TrimStart();allowed=text.StartsWith("++",StringComparison.Ordinal)||text.StartsWith("--",StringComparison.Ordinal);}
            if(!allowed)issues.Add(new("CSN2001","Only invocation, object creation, assignment or increment/decrement is a statement expression.",tree.Span(value),IssueCategory.Syntax));
        }
        return Array.AsReadOnly(issues.ToArray());
    }
    // ECMA-334 fourth edition §15.14/§26.1 and Version4 §8.2/§8.14/§10.14:
    // Containment is determined
    // from generated syntax; return types, conversions and execution are deferred.
    private static void CheckIterators(SyntaxTree tree,Version version,List<ParseIssue> issues,HashSet<int>? safeBodies)
    {
        string Kind(int node)=>tree.Language!.GetKindName(tree.Kind(node));
        string Text(int node){var span=tree.Span(node);return tree.Text.Substring(span.Start,span.Length);}
        bool Boundary(int node)=>Kind(node) is "MethodDeclaration" or "OperatorDeclaration" or "ConversionDeclaration" or "CheckedOperatorDeclaration" or "CheckedConversionDeclaration" or
            "Accessor" or "EventAccessor" or "ConstructorDeclaration" or "DestructorDeclaration" or "AnonymousMethodExpression" or "LambdaExpression" or
            "StaticAnonymousMethodExpression" or "StaticLambdaExpression" or "SynchronousLocalFunction" or "AsynchronousLocalFunction" or "ExternLocalFunction" or "TopLevelStatementSequence"
            || CSharp11StaticInterfacePolicy.IsQualifiedOperator(Kind(node));
        int Owner(int node,bool inheritAnonymousUnsafeContext=false)
        {
            for(int parent=tree.Parent(node);parent>=0;parent=tree.Parent(parent))
                if(Boundary(parent) &&
                    !(inheritAnonymousUnsafeContext && Kind(parent) is ("AnonymousMethodExpression" or "LambdaExpression" or "StaticAnonymousMethodExpression" or "StaticLambdaExpression")))
                    return parent;
            return SyntaxTree.NoNode;
        }
        void Error(int node,string message)=>issues.Add(new("CSN2022",message,tree.Span(node),IssueCategory.Syntax));

        int IteratorBody(int owner) => Kind(owner) switch
        {
            "MethodDeclaration" => MethodDeclarationNode.Create(tree,owner).Body.Index,
            "OperatorDeclaration" => OperatorDeclarationNode.Create(tree,owner).Body.Index,
            "ConversionDeclaration" => ConversionDeclarationNode.Create(tree,owner).Body.Index,
            "CheckedOperatorDeclaration" => CheckedOperatorDeclarationNode.Create(tree,owner).Body.Index,
            "CheckedConversionDeclaration" => CheckedConversionDeclarationNode.Create(tree,owner).Body.Index,
            var kind when CSharp11StaticInterfacePolicy.IsQualifiedOperator(kind) =>
                CSharp11StaticInterfacePolicy.QualifiedOperatorBody(tree, owner, kind),
            "Accessor" => AccessorNode.Create(tree,owner).Body.Index,
            "SynchronousLocalFunction" => SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,owner).Body.Index,
            _ => AsynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,owner).Body.Index,
        };

        int UnsafeModifier(int owner)
        {
            if (Kind(owner) is "SynchronousLocalFunction" or "AsynchronousLocalFunction")
                return CSharp5ContextPolicy.UnsafeLocalModifier(tree,owner);
            int member = CSharp5ContextPolicy.ContainingMember(tree,owner);
            if (member >= 0)
                foreach (var modifier in MemberDeclarationNode.Create(tree,member).Modifiers)
                    if (Kind(modifier.Index) == "UnsafeModifier") return modifier.Index;
            return SyntaxTree.NoNode;
        }

        var iterators=new HashSet<int>();
        var iteratorIndexers=new HashSet<int>();
        for(int node=0;node<tree.NodeCount;node++)
        {
            string kind=Kind(node);
            if(kind is not ("YieldReturnStatement" or "YieldBreakStatement"))continue;
            int owner=Owner(node);
            if (owner >= 0 && Kind(owner) == "TopLevelStatementSequence")
            {
                Error(node, "Top-level statements cannot use yield.");
                continue;
            }
            if(owner<0 || Kind(owner) is not ("MethodDeclaration" or "OperatorDeclaration" or "ConversionDeclaration" or "CheckedOperatorDeclaration" or "CheckedConversionDeclaration" or "Accessor" or
                "SynchronousLocalFunction" or "AsynchronousLocalFunction") && !CSharp11StaticInterfacePolicy.IsQualifiedOperator(Kind(owner)))
            {
                Error(node, version.Major < 7
                    ? "A yield statement requires a method, operator or accessor body and cannot occur in an anonymous method."
                    : "A yield statement requires a method, local function, operator or accessor body.");
                continue;
            }

            if (iterators.Add(owner))
            {
                if (safeBodies is not null && IteratorBody(owner) is var body && body >= 0)
                {
                    safeBodies.Add(body);
                    if (Kind(owner) == "Accessor")
                        for (int parent = tree.Parent(owner); parent >= 0; parent = tree.Parent(parent))
                        {
                            if (Kind(parent) == "PropertyDeclaration") break;
                            if (Kind(parent) != "IndexerDeclaration") continue;
                            iteratorIndexers.Add(parent);
                            break;
                        }
                }
                if (version.Major is >= 7 and < 13 && UnsafeModifier(owner) is var modifier && modifier >= 0)
                    issues.Add(UnavailableFeature("The unsafe modifier on an iterator declaration requires C# 13.",tree.Span(modifier)));
            }

            bool unsafeYieldReturn = false;
            for(int parent=tree.Parent(node);parent>=0&&parent!=owner;parent=tree.Parent(parent))
            {
                if(Kind(parent)=="FinallyClause")Error(node,"A yield statement cannot occur in a finally clause.");
                if(version.Major>=13 && kind=="YieldReturnStatement" && Kind(parent)=="UnsafeBlock")
                    unsafeYieldReturn = true;
                if(kind=="YieldReturnStatement" && Kind(parent)=="TryStatement")
                {
                    var statement=SyntaxView.Cast<TryStatementNode>(tree,parent);
                    bool hasCatch=false;
                    var pending=new Stack<int>();pending.Push(statement.Handlers.Index);
                    while(pending.TryPop(out int part))
                    {
                        if(Kind(part) is "SpecificCatchClause" or "GeneralCatchClause"){hasCatch=true;break;}
                        if(Kind(part) is "Block" or "AnonymousMethodExpression")continue;
                        for(int c=0;c<tree.ChildCount(part);c++){int child=tree.Child(part,c);if(child!=SyntaxTree.NoNode)pending.Push(child);}
                    }
                    if(hasCatch)Error(node,"A yield return statement cannot occur in a try statement containing catches.");
                }
            }
            if (unsafeYieldReturn) Error(node,"A yield return statement cannot occur in an unsafe block.");
        }
        if (iterators.Count == 0) return;

        bool InSafeIteratorContext(int node)
        {
            for (int parent = tree.Parent(node); parent >= 0; parent = tree.Parent(parent))
            {
                if (Kind(parent) == "TypeOfExpression" || CSharp5ContextPolicy.IntroducesUnsafeContext(tree, parent))
                    return false;
                if (safeBodies?.Contains(parent) == true) return true;
            }
            return false;
        }

        bool IsIteratorIndexerParameter(int node, int owner)
        {
            for (int parent = tree.Parent(node); parent >= 0 && parent != owner; parent = tree.Parent(parent))
                if (Kind(parent) == "IndexerParameterList")
                    return iteratorIndexers.Contains(tree.Parent(parent));
            return false;
        }

        for(int node=0;node<tree.NodeCount;node++)
        {
            string kind=Kind(node);
            if (version.Major >= 7 && kind is ("PointerTypeName" or "VoidPointerTypeName" or "PointerNonArrayType" or
                "FunctionPointerType" or "PointerIndirectionExpression" or "PointerMemberExpression" or
                "GenericPointerMemberExpression" or "AddressExpression"))
            {
                if (tree.Parent(node) >= 0 && Kind(tree.Parent(node)) == "PointerTypeName") continue;
                if (safeBodies is not null && InSafeIteratorContext(node))
                    Error(node,"Pointer syntax in an iterator body requires an explicit unsafe context.");
                else if (safeBodies is null && iterators.Contains(Owner(node, inheritAnonymousUnsafeContext: true)))
                    issues.Add(UnavailableFeature("Pointer syntax in an iterator body requires C# 13.",tree.Span(node)));
                continue;
            }
            if(kind is not ("FixedParameter" or "JumpStatement" or "RefReturnStatement" or "UnsafeBlock"))continue;
            // Before C# 13 anonymous functions inherit their enclosing iterator's unsafe restriction.
            bool inheritAnonymousUnsafeContext=kind=="UnsafeBlock" && version.Major is >=7 and <13;
            int owner=Owner(node,inheritAnonymousUnsafeContext);
            bool ownedByIterator = iterators.Contains(owner);
            if(kind=="FixedParameter")
            {
                var parameter=SyntaxView.Cast<FixedParameterNode>(tree,node);
                if (safeBodies is not null && IsDirectPointerType(tree, parameter.Type.Index) &&
                    (ownedByIterator || IsIteratorIndexerParameter(node,owner)))
                    Error(parameter.Type.Index,"An iterator cannot declare a pointer parameter.");
                if (!ownedByIterator) continue;
                if(parameter.Mode.HasValue && (version.Major<7 ||
                    (!CSharp7RefPolicy.IsInputParameter(tree,node) && !CSharp5ContextPolicy.IsAsyncFunction(tree,owner))))
                    Error(node,"An iterator member cannot declare ref or out parameters.");
            }
            if (!ownedByIterator) continue;
            if(kind=="JumpStatement")
            {
                int first=node;while(first!=SyntaxTree.NoNode && tree.ChildCount(first)>0)first=tree.Child(first,0);
                if(first!=SyntaxTree.NoNode && Text(first)=="return")Error(node,"An iterator block cannot contain an ordinary return statement.");
            }
            if(kind=="RefReturnStatement")Error(node,"An iterator block cannot contain an ordinary return statement.");
            if(kind=="UnsafeBlock" && version.Major<13)Error(node,"An iterator block cannot contain an unsafe context.");
        }
    }
    internal static bool IsDirectPointerType(SyntaxTree tree, int node)
    {
        if (!TypeSyntaxTypeReference.Is(tree, node) || tree.ChildCount(node) < 2) return false;
        var type = TypeSyntaxTypeReference.Create(tree, node);
        return type.Ranks.Count == 0 && type.Element.Index >= 0 &&
            tree.Language!.GetKindName(tree.Kind(type.Element.Index)) is
                ("PointerTypeName" or "VoidPointerTypeName" or "FunctionPointerTypeName");
    }

    internal static ParseIssue UnavailableFeature(string message, TextSpan span) =>
        new("CSN2003", message, span, IssueCategory.UnavailableFeature);

    private static bool ConditionalAccessTarget(SyntaxTree tree, int node)
    {
        node = CSharp8NullablePolicy.WithoutParentheses(tree, node);
        while (node >= 0)
        {
            string kind = tree.Language!.GetKindName(tree.Kind(node));
            if (kind is "NullConditionalAccess" or "NullConditionalElementAccess" or "ConditionalAccessAssignment")
                return true;
            if (kind == "TupleExpression")
            {
                foreach (var item in TupleExpressionExpression.Create(tree, node).Items)
                    if (ConditionalAccessTarget(tree, item.Value.Index))
                        return true;
                return false;
            }
            // Follow only unparenthesized dependent postfixes. A conditional access in
            // an index, argument, or parenthesized receiver belongs to another expression.
            if (kind is not ("MemberExpression" or "GenericMemberExpression" or "InvocationExpression" or
                "ElementExpression" or "NamedElementExpression" or "MixedNamedElementExpression" or
                "InElementExpression" or "NullForgivingExpression") || tree.ChildCount(node) == 0)
                return false;
            node = tree.Child(node, 0);
        }
        return false;
    }

    internal static bool IsAssignmentKind(string kind) =>
        kind is "AssignmentExpression" or "RefAssignmentExpression" or "NullCoalescingAssignmentExpression" or "UnsignedRightShiftAssignmentExpression" or "ConditionalAccessAssignment";

    private static bool IsPrefixUnaryKind(string kind) =>
        kind is "UnaryExpression" or "IndexFromEndExpression" or "CastExpression" or
            "PointerIndirectionExpression" or "AddressExpression";

    private static bool IsRangeKind(string kind) =>
        kind is "RangeExpression" or "RangeFromExpression" or "RangeToExpression" or "UnboundedRangeExpression";

    private static bool IsStackAllocation(string kind) => kind is "StackAllocExpression" or "InitializedStackAllocExpression";

    private static bool IsPrimaryKind(string kind, Version version) => (version.Major >= 8 && IsStackAllocation(kind)) || kind is "GenericNameExpression" or "GenericBaseMemberExpression" or "GenericPredefinedMemberExpression" or "GenericMemberExpression" or "UnboundTypeOfExpression" or "AnonymousMethodExpression" or "StaticAnonymousMethodExpression" or "DefaultValueExpression" or "DefaultLiteralExpression" or "AliasNameExpression" or "GenericPointerMemberExpression" or "NameExpression" or "BackingFieldExpression" or "LiteralExpression" or "EscapeLiteralExpression" or "EscapeUtf8StringExpression" or
        "CollectionExpression" or "CollectionExpressionWithArguments" or "NumericLiteralExpression" or "LeadingSeparatorNumericLiteralExpression" or "Utf8StringExpression" or "RawStringExpression" or "Utf8RawStringExpression" or "RawInterpolatedStringExpression" or "TupleExpression" or "ThisExpression" or
        "BaseMemberExpression" or "BaseIndexExpression" or "NamedBaseIndexExpression" or "MixedNamedBaseIndexExpression" or "InBaseIndexExpression" or "ParenthesizedExpression" or "ObjectCreationExpression" or "TargetTypedNewExpression" or "InitializedObjectExpression" or "AnonymousObjectExpression" or "ImplicitArrayExpression" or
        "SizedArrayExpression" or "InitializedArrayExpression" or "SizeOfBuiltinExpression" or "TypeOfExpression" or
        "CheckedExpression" or "UncheckedExpression" or "PredefinedMemberExpression" or "MemberExpression" or
        "InvocationExpression" or "ElementExpression" or "NamedElementExpression" or "MixedNamedElementExpression" or "InElementExpression" or "PostfixIncrementExpression" or "PostfixDecrementExpression" or
        "NullConditionalAccess" or "NullConditionalElementAccess" or "ConditionalAccessAssignment" or "NameofExpression" or "NameofInvocation" or "UnboundNameofExpression" or "InterpolatedRegularText" or "InterpolatedRegularString" or "InterpolatedVerbatimText" or "InterpolatedVerbatimString" or
        "AlternateInterpolatedVerbatimText" or "AlternateInterpolatedVerbatimString" or "EscapeInterpolatedText" or "EscapeInterpolatedString" or
        "AnnotatedSizedArrayExpression" or "AnnotatedInitializedArrayExpression" or "NullForgivingExpression" or
        "PointerMemberExpression" or "SizeOfExtendedExpression";
    private static bool IsIdentifierPartAt(string text,int index,Version version)
    {
        char c=text[index];
        if(UnicodePolicy.UsesUnicode4(version))
        {
            if(char.IsLowSurrogate(c)&&index>0&&char.IsHighSurrogate(text[index-1]))index--;
            if(char.IsHighSurrogate(text[index])&&index+1<text.Length&&char.IsLowSurrogate(text[index+1]))
                return CSharp2UnicodeTables.IsPart(char.ConvertToUtf32(text,index));
            return UnicodePolicy.IsPart(c,version);
        }
        return IsIdentifierPart(c);
    }
    private static bool IsIdentifierPart(char c)=>char.IsLetterOrDigit(c)||c=='_'||
        char.GetUnicodeCategory(c) is UnicodeCategory.LetterNumber or UnicodeCategory.ConnectorPunctuation or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.Format;
}
