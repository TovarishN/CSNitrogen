using CSNitrogen.Syntax;
using Nitrogen;
namespace CSNitrogen.Parsing;

/// <summary>Version 4 source-local rules; parameter binding and value/type legality are separate.</summary>
internal static class CSharp4ContextPolicy
{
    internal static IReadOnlyList<ParseIssue> Check(SyntaxTree tree,Version version)
    {
        if(version.Major<4)return Array.Empty<ParseIssue>();
        var issues=new List<ParseIssue>();
        string Kind(int n)=>tree.Language!.GetKindName(tree.Kind(n));
        string Text(int n){var s=tree.Span(n);return tree.Text.Substring(s.Start,s.Length);}
        void Error(int n,string message)=>issues.Add(new("CSN2040",message,tree.Span(n),IssueCategory.Syntax));
        int Owner(int n,params string[] kinds)
        {for(int p=tree.Parent(n);p>=0;p=tree.Parent(p))if(kinds.Contains(Kind(p),StringComparer.Ordinal))return p;return -1;}
        var namedOwners=new HashSet<int>();
        var optionalOwners=new HashSet<int>();
        var names=new Dictionary<int,HashSet<string>>();
        void Named(int owner,int label)
        {
            if(owner<0)return;
            namedOwners.Add(owner);
            if(!UnicodePolicy.TryNormalize(Text(label),version,true,out var name))return;
            if(!names.TryGetValue(owner,out var seen))names[owner]=seen=new(StringComparer.Ordinal);
            if(!seen.Add(name))Error(label,"A named argument cannot repeat a logical parameter name in the same argument list.");
        }
        for(int n=0;n<tree.NodeCount;n++)
        {
            string kind=Kind(n);
            if(kind is "Argument" or "PositionalAttributeArgument")
            {
                int owner;
                int name=-1;
                if(kind=="Argument")
                {
                    var argument=SyntaxView.Cast<ArgumentNode>(tree,n);
                    owner=Owner(n,"Arguments","NullConditionalElementAccess","ElementBinding","IndexInitializer","InIndexArguments");
                    if(argument.Name.HasValue)name=argument.Name.Value.Index;
                }
                else
                {
                    var argument=SyntaxView.Cast<PositionalAttributeArgumentNode>(tree,n);
                    owner=Owner(n,"Attribute");
                    if(argument.Name.HasValue)name=argument.Name.Value.Index;
                }
                if(name>=0)
                {
                    var label=SyntaxView.Cast<NamedArgumentNameArgumentName>(tree,name).Name;
                    Named(owner,label.Index);
                }
                else if(owner>=0&&namedOwners.Contains(owner) && version<new Version(7,2))
                    Error(n,"In C# 4 through 7.1, positional arguments must precede named arguments.");
            }
            else if(kind=="NamedIndexArgument")
            {
                var argument=SyntaxView.Cast<NamedIndexArgumentNode>(tree,n);
                Named(Owner(n,"NamedIndexArguments","MixedNamedIndexArguments"),argument.Name.Index);
            }
            else if (kind == "OptionalLambdaSignature")
                CheckLambdaSignature(tree, n, issues);
            else if(kind=="FixedParameter")
            {
                var parameter=SyntaxView.Cast<FixedParameterNode>(tree,n);
                int owner=Owner(n,"Parameters","IndexerParameterList");
                if(parameter.Default.HasValue)
                {
                    if(owner>=0)optionalOwners.Add(owner);
                    if(parameter.Mode.HasValue&&Text(parameter.Mode.Value.Index) is "ref" or "out")
                        Error(parameter.Default.Value.Index,"A ref or out parameter cannot have a default argument.");
                    int declaration=Owner(n,"LocalFunctionHeader","MethodDeclaration","InterfaceMethod","ConstructorDeclaration","DelegateDeclaration","IndexerDeclaration","OperatorDeclaration","ConversionDeclaration");
                    bool inputParameter=parameter.Mode.HasValue&&Kind(parameter.Mode.Value.Index)=="InParameter";
                    if(!inputParameter&&declaration>=0&&Kind(declaration) is ("OperatorDeclaration" or "ConversionDeclaration")&&
                        !CSharp11StaticInterfacePolicy.AllowsOptionalOperatorParameters(tree,declaration,version))
                        Error(parameter.Default.Value.Index,"Operator and conversion parameters cannot have default arguments.");
                }
                else if(owner>=0&&optionalOwners.Contains(owner))
                    Error(n,"A required parameter cannot follow an optional parameter.");
            }
            else if(kind=="TypeParameter")
            {
                var parameter=SyntaxView.Cast<TypeParameterNode>(tree,n);
                if(!parameter.Variance.HasValue)continue;
                int owner=Owner(n,"ClassDeclaration","StructDeclaration","InterfaceDeclaration","RecordDeclaration","DelegateDeclaration","MethodDeclaration","InterfaceMethod");
                if(owner<0||Kind(owner) is not ("InterfaceDeclaration" or "DelegateDeclaration"))
                    Error(parameter.Variance.Value.Index,"Variance annotations require an interface or delegate type parameter.");
            }
        }
        return issues.AsReadOnly();
    }

    private static void CheckLambdaSignature(SyntaxTree tree, int node, List<ParseIssue> issues)
    {
        if (tree.ChildCount(node) < 3) return;
        var signature = OptionalLambdaSignatureAttributedLambdaSignature.Create(tree, node);
        bool seenDefault = false;
        foreach (var item in signature.Items)
        {
            if (OptionalLambdaParameterNode.Is(tree, item.Index) && tree.ChildCount(item.Index) >= 2)
            {
                var optional = OptionalLambdaParameterNode.Create(tree, item.Index);
                seenDefault = true;
                var explicitParameter = optional.Parameter;
                if (explicitParameter.Index < 0 || tree.ChildCount(explicitParameter.Index) < 2) continue;
                var parameter = explicitParameter.Parameter;
                if (parameter.Index >= 0 && tree.ChildCount(parameter.Index) >= 4
                    && parameter.Mode.HasValue && tree.GetText(parameter.Mode.Value.Index) is "ref" or "out")
                    Error(optional.Default.Index, "A ref or out parameter cannot have a default argument.");
            }
            else if (LambdaParameterArrayNode.Is(tree, item.Index) && tree.ChildCount(item.Index) >= 4)
                CheckParameterArray(LambdaParameterArrayNode.Create(tree, item.Index).Type.Index);
            else if (seenDefault && AttributedExplicitParameterNode.Is(tree, item.Index))
                Error(item.Index, "A required parameter cannot follow an optional parameter.");
        }

        void CheckParameterArray(int type)
        {
            if (TypeSyntaxTypeReference.Is(tree, type) && tree.ChildCount(type) >= 2)
            {
                var spelling = TypeSyntaxTypeReference.Create(tree, type);
                if (spelling.Ranks.Count > 0) CheckRank(spelling.Ranks[0]);
                else if (BuiltinTypeNameTypeBase.Is(tree, spelling.Element.Index))
                    Error(type, "A params parameter cannot have a predefined non-array type.");
            }
            else if (AnnotatedArrayTypeNameTypeReference.Is(tree, type) && tree.ChildCount(type) > 0)
            {
                var spelling = AnnotatedArrayTypeNameTypeReference.Create(tree, type).Value;
                if (spelling.Index < 0 || tree.ChildCount(spelling.Index) < 4) return;

                // A nullable annotation ends the current group of ranks. The outer
                // array begins at the first rank of the last group.
                var outer = spelling.Leading.Count > 0 ? spelling.Leading[0].Value : spelling.First.Rank;
                bool startsGroup = true;
                foreach (var rank in spelling.Rest)
                {
                    bool annotated = AnnotatedArrayRankNode.Is(tree, rank.Index);
                    if (startsGroup)
                        outer = annotated ? AnnotatedArrayRankNode.Create(tree, rank.Index).Rank
                            : ArrayRankNode.Create(tree, rank.Index);
                    startsGroup = annotated;
                }
                CheckRank(outer);
            }
        }

        void CheckRank(ArrayRankNode rank)
        {
            if (rank.Index >= 0 && tree.ChildCount(rank.Index) >= 2 && rank.Commas.Count > 0)
                Error(rank.Index, "A params array must be one-dimensional.");
        }

        void Error(int index, string message)
        {
            if (index >= 0) issues.Add(new("CSN2040", message, tree.Span(index), IssueCategory.Syntax));
        }
    }
}
