using CSNitrogen.Syntax;
using Nitrogen;
namespace CSNitrogen.Parsing;

/// <summary>Source-local async/await restrictions; no task typing, binding or execution.</summary>
internal static class CSharp5ContextPolicy
{
 internal static int ContainingMember(SyntaxTree tree,int node)
 {
  for(int parent=tree.Parent(node);parent>=0;parent=tree.Parent(parent))
   if(MemberDeclarationNode.Is(tree,parent))return parent;
  return SyntaxTree.NoNode;
 }

 internal static bool IsAsyncFunction(SyntaxTree tree,int owner)
 {
  if(owner<0)return false;
  if(AsynchronousLocalFunctionLocalFunctionDeclaration.Is(tree,owner))return true;
  if(ExternLocalFunctionLocalFunctionDeclaration.Is(tree,owner))return ExternModifier(tree,owner,"async")>=0;
  if(LambdaExpressionExpression.Is(tree,owner))return LambdaExpressionExpression.Create(tree,owner).Async.HasValue;
  if(AnonymousMethodExpressionExpression.Is(tree,owner))return AnonymousMethodExpressionExpression.Create(tree,owner).Async.HasValue;
  if(StaticLambdaExpressionExpression.Is(tree,owner))
   return HasAsync(StaticLambdaExpressionExpression.Create(tree,owner).Modifiers);
  if(StaticAnonymousMethodExpressionExpression.Is(tree,owner))
   return HasAsync(StaticAnonymousMethodExpressionExpression.Create(tree,owner).Modifiers);
  if(!MethodDeclarationNode.Is(tree,owner))return false;
  int member=ContainingMember(tree,owner);
  if(member<0)return false;
  foreach(var modifier in MemberDeclarationNode.Create(tree,member).Modifiers)
   if(AsyncModifierModifier.Is(tree,modifier.Index))return true;
  return false;
 }

 private static bool HasAsync(StaticAnonymousModifiersNode modifiers) =>
  modifiers.Index>=0&&(modifiers.Leading.HasValue||modifiers.Trailing.HasValue);

 internal static int ExternModifier(SyntaxTree tree,int owner,string spelling)
 {
  var modifiers=ExternLocalFunctionLocalFunctionDeclaration.Create(tree,owner).Modifiers;
  if(modifiers.Index>=0)
   foreach(var modifier in modifiers.Items)
    if(modifier.Index>=0&&tree.GetText(modifier.Index).SequenceEqual(spelling))return modifier.Index;
  return SyntaxTree.NoNode;
 }

 internal static int UnsafeLocalModifier(SyntaxTree tree,int owner)
 {
  int UnsafePart(Optional<LocalFunctionModifierNode> modifier)
  {
   if(!modifier.HasValue)return SyntaxTree.NoNode;
   int node=modifier.Value.Index;
   if(StaticThenUnsafeLocalFunctionModifierLocalFunctionModifier.Is(tree,node))
    return StaticThenUnsafeLocalFunctionModifierLocalFunctionModifier.Create(tree,node).Unsafe.Index;
   if(UnsafeThenStaticLocalFunctionModifierLocalFunctionModifier.Is(tree,node))
    return UnsafeThenStaticLocalFunctionModifierLocalFunctionModifier.Create(tree,node).Unsafe.Index;
   return UnsafeLocalFunctionModifierLocalFunctionModifier.Is(tree,node)?node:SyntaxTree.NoNode;
  }

  if(SynchronousLocalFunctionLocalFunctionDeclaration.Is(tree,owner))
   return UnsafePart(SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,owner).Modifier);
  if(ExternLocalFunctionLocalFunctionDeclaration.Is(tree,owner))return ExternModifier(tree,owner,"unsafe");
  if(!AsynchronousLocalFunctionLocalFunctionDeclaration.Is(tree,owner))return SyntaxTree.NoNode;
  int modifiers=AsynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,owner).Modifiers.Index;
  if(modifiers<0||tree.ChildCount(modifiers)<3)return SyntaxTree.NoNode;
  var local=AsyncLocalFunctionModifiersNode.Create(tree,modifiers);
  int leading=UnsafePart(local.Leading);
  return leading>=0?leading:UnsafePart(local.Trailing);
 }

 internal static bool IntroducesUnsafeContext(SyntaxTree tree,int node)
 {
  bool HasUnsafe(SyntaxList<ModifierNode> modifiers)
  {
   foreach(var modifier in modifiers)
    if(UnsafeModifierModifier.Is(tree,modifier.Index))return true;
   return false;
  }

  return tree.Language!.GetKindName(tree.Kind(node)) switch
  {
   "UnsafeBlock"=>true,
   "MemberDeclaration"=>HasUnsafe(MemberDeclarationNode.Create(tree,node).Modifiers),
   "ClassDeclaration"=>HasUnsafe(ClassDeclarationNode.Create(tree,node).Modifiers),
   "StructDeclaration"=>HasUnsafe(StructDeclarationNode.Create(tree,node).Modifiers),
   "RecordDeclaration"=>HasUnsafe(RecordDeclarationNode.Create(tree,node).Modifiers),
   "UnionDeclaration"=>HasUnsafe(UnionDeclarationNode.Create(tree,node).Modifiers),
   "InterfaceDeclaration"=>HasUnsafe(InterfaceDeclarationNode.Create(tree,node).Modifiers),
   "DelegateDeclaration"=>HasUnsafe(DelegateDeclarationNode.Create(tree,node).Modifiers),
   "SynchronousLocalFunction" or "AsynchronousLocalFunction" or "ExternLocalFunction"=>UnsafeLocalModifier(tree,node)>=0,
   _=>false,
  };
 }

 internal static bool IsAwaitOperation(string kind) => kind is "AwaitExpression" or "AwaitUsingDeclaration" or
  "AwaitUsingStatement" or "AwaitForeachStatement" or "AwaitReferenceForeachStatement" or
  "AwaitDeconstructingForeachStatement" or "AwaitScopedReferenceForeachStatement";

 internal static IReadOnlyList<ParseIssue> Check(SyntaxTree tree,Version version,IReadOnlySet<int>? safeIteratorBodies=null)
 {
  if(version.Major<5)return Array.Empty<ParseIssue>();
  var issues=new List<ParseIssue>();
  string Kind(int n)=>tree.Language!.GetKindName(tree.Kind(n));
  bool RawAwait(int n){var span=tree.Span(n);return span.Length==5&&tree.Text.AsSpan(span.Start,span.Length).SequenceEqual("await");}
  void Error(string code,int n,string message)=>issues.Add(new(code,message,tree.Span(n),IssueCategory.Syntax));
  bool Within(int n,int owner){for(int p=n;p>=0;p=tree.Parent(p))if(p==owner)return true;return false;}
  bool IsFunction(string kind)=>kind is "MethodDeclaration" or "LambdaExpression" or "AnonymousMethodExpression" or
   "StaticLambdaExpression" or "StaticAnonymousMethodExpression" or
   "SynchronousLocalFunction" or "AsynchronousLocalFunction" or "ExternLocalFunction" or "TopLevelStatementSequence";
  int Function(int n)
  {
   for(int p=tree.Parent(n);p>=0;p=tree.Parent(p))
    if(IsFunction(Kind(p)))return p;
   return -1;
  }
  int Member(int n)=>ContainingMember(tree,n);
  bool Async(int owner)=>owner>=0&&(Kind(owner)=="TopLevelStatementSequence"||IsAsyncFunction(tree,owner));
  int Body(int owner)=>Kind(owner) switch
  {
   "MethodDeclaration"=>SyntaxView.Cast<MethodDeclarationNode>(tree,owner).Body.Index,
   "TopLevelStatementSequence"=>owner,
   "LambdaExpression"=>SyntaxView.Cast<LambdaExpressionExpression>(tree,owner).Body.Index,
   "AnonymousMethodExpression"=>SyntaxView.Cast<AnonymousMethodExpressionExpression>(tree,owner).Body.Index,
   "StaticLambdaExpression"=>StaticLambdaExpressionExpression.Create(tree,owner).Body.Index,
   "StaticAnonymousMethodExpression"=>StaticAnonymousMethodExpressionExpression.Create(tree,owner).Body.Index,
   "SynchronousLocalFunction"=>SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,owner).Body.Index,
   "AsynchronousLocalFunction"=>AsynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,owner).Body.Index,
   _=>SyntaxTree.NoNode,
  };
  bool AsyncLexicalContext(int n)
  {
   for(int p=tree.Parent(n);p>=0;p=tree.Parent(p))
   {
    string kind=Kind(p);
    if(kind is "SynchronousLocalFunction" or "AsynchronousLocalFunction")
    {
     bool async=kind=="AsynchronousLocalFunction";
     int signature=async
      ?AsynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,p).Header.Signature.Index
      :SynchronousLocalFunctionLocalFunctionDeclaration.Create(tree,p).Header.Signature.Index;
     if(Within(n,signature)||Within(n,Body(p)))return async;
     continue;
    }
    if(kind=="ExternLocalFunction")
    {
     var signature=ExternLocalFunctionLocalFunctionDeclaration.Create(tree,p).Header.Signature;
     if(Within(n,signature.Index))return Async(p);
     continue;
    }
    if(IsFunction(kind)&&Async(p)&&(kind!="MethodDeclaration"||Within(n,Body(p))))return true;
   }
   return false;
  }
  bool Unsafe(int n)
  {
   for(int p=tree.Parent(n);p>=0;p=tree.Parent(p))
   {
    if(safeIteratorBodies?.Contains(p)==true)return false;
    if(IntroducesUnsafeContext(tree,p))return true;
   }
   return false;
  }
  bool ForbiddenQueryPosition(int node,int clause)
  {
   switch(Kind(clause))
   {
    case "FromClause":
     var from=SyntaxView.Cast<FromClauseNode>(tree,clause);
     int parent=tree.Parent(clause);
     return parent<0||Kind(parent)!="QueryExpression"||SyntaxView.Cast<QueryExpressionExpression>(tree,parent).From.Index!=clause||!Within(node,from.Source.Index);
    case "JoinClause":return !Within(node,SyntaxView.Cast<JoinClauseNode>(tree,clause).Source.Index);
    case "LetClause":case "WhereClause":case "SelectClause":case "GroupClause":case "OrderByClause":return true;
    default:return false;
   }
  }
  for(int n=0;n<tree.NodeCount;n++)
  {
   string kind=Kind(n);int owner;
   if(IsAwaitOperation(kind))
   {
    int keyword=kind switch
    {
     "AwaitUsingDeclaration"=>AwaitUsingDeclarationStatement.Create(tree,n).Await.Index,
     "AwaitUsingStatement"=>AwaitUsingStatementEmbeddedStatement.Create(tree,n).Await.Index,
     "AwaitForeachStatement"=>AwaitForeachStatementEmbeddedStatement.Create(tree,n).Await.Index,
     "AwaitReferenceForeachStatement"=>AwaitReferenceForeachStatementEmbeddedStatementExtension.Create(tree,n).Await.Index,
     "AwaitScopedReferenceForeachStatement"=>AwaitScopedReferenceForeachStatementEmbeddedStatementExtension.Create(tree,n).Await.Index,
     "AwaitDeconstructingForeachStatement"=>AwaitDeconstructingForeachStatementEmbeddedStatement.Create(tree,n).Await.Index,
     _=>AwaitExpressionExpression.Create(tree,n).Keyword.Index,
    };
    owner=Function(n);string? reason=null;
    if(!Async(owner)||!Within(n,Body(owner)))reason="An await expression requires the body of an async function, including within nested anonymous functions.";
    else if(Unsafe(n))reason="An await expression is not permitted in an unsafe context in this supported source profile.";
    else
     for(int p=tree.Parent(n);p>=0&&p!=owner;p=tree.Parent(p))
     {
      if(version.Major==5&&Kind(p) is "CatchClause" or "FinallyClause")reason="C# 5 does not permit await inside catch or finally blocks of this async function.";
      else if(Kind(p)=="LockStatement"&&Within(n,SyntaxView.Cast<LockStatementNode>(tree,p).Body.Index))reason="Await is not permitted inside the body of a lock statement.";
      else if(ForbiddenQueryPosition(n,p))reason="This query position is translated into a non-async anonymous function and cannot contain await.";
      if(reason is not null)break;
     }
    if(reason is not null)Error("CSN2050",keyword,reason);
   }
   else if(version.Major<8 && kind is ("YieldReturnStatement" or "YieldBreakStatement"))
   {
    owner=Function(n);
    if(owner>=0 && Kind(owner) is ("MethodDeclaration" or "AsynchronousLocalFunction") && Async(owner))
     issues.Add(CSharpSyntaxPolicy.UnavailableFeature("Async iterators require C# 8.",tree.Span(n)));
   }
   else if(kind=="Identifier"&&RawAwait(n))
   {
    if(AsyncLexicalContext(n))
     Error("CSN2051",n,"Raw await cannot be used as an identifier in an async function; escaped identifier spellings remain distinct lexical forms.");
   }
   else if(kind=="MethodDeclaration"&&Async(n)&&Kind(Body(n)) is not ("Block" or "ExpressionBody"))
   {
    // Version5 main6913: a method whose method-body is a semicolon may not include async.
    foreach(var modifier in SyntaxView.Cast<MemberDeclarationNode>(tree,Member(n)).Modifiers)
     if(Kind(modifier.Index)=="AsyncModifier")Error("CSN2053",modifier.Index,"A method with a semicolon body cannot have the async modifier.");
   }
   else if(kind=="ScopedParamsParameter" && Async(Function(n)))
   {
    int scope=ScopedParamsParameterNode.Create(tree,n).Scope.Index;
    Error("CSN2052",scope,"An async function cannot have a scoped parameter of ref struct type.");
   }
   else if(kind=="ModifiedImplicitLambdaParameter" && Async(Function(n)))
   {
    var parameter=ModifiedImplicitLambdaParameterNode.Create(tree,n);
    if(parameter.Mode.HasValue)Error("CSN2052",parameter.Mode.Value.Index,tree.GetText(parameter.Mode.Value.Index).SequenceEqual("in")
     ?"The formal parameter list of an async function cannot contain in parameters."
     :"The formal parameter list of an async function cannot contain ref or out parameters.");
    else if(parameter.Scope.HasValue)
     Error("CSN2052",parameter.Scope.Value.Index,"An async function cannot have a scoped parameter of ref struct type.");
   }
   else if(kind is "FixedParameter" or "AnonymousParameter")
   {
    owner=Function(n);if(!Async(owner))continue;
    var (mode,scope)=kind=="FixedParameter"
     ?(FixedParameterNode.Create(tree,n).Mode,FixedParameterNode.Create(tree,n).Scope)
     :(AnonymousParameterNode.Create(tree,n).Mode,AnonymousParameterNode.Create(tree,n).Scope);
    if(mode.HasValue)Error("CSN2052",mode.Value.Index,Kind(mode.Value.Index) is "InParameter" or "InThisParameter"
     ?"The formal parameter list of an async function cannot contain in parameters."
     :"The formal parameter list of an async function cannot contain ref or out parameters.");
    else if(scope.HasValue)
     Error("CSN2052",scope.Value.Index,"An async function cannot have a scoped parameter of ref struct type.");
    if(version.Major>=13||ExternLocalFunctionLocalFunctionDeclaration.Is(tree,owner)&&kind=="FixedParameter")
    {
     int type=kind=="FixedParameter"
      ? FixedParameterNode.Create(tree,n).Type.Index
      : AnonymousParameterNode.Create(tree,n).Type.Index;
     if(CSharpSyntaxPolicy.IsDirectPointerType(tree,type))
      Error("CSN2052",type,"The formal parameter list of an async function cannot contain pointer parameters.");
    }
   }
  }
  return issues.AsReadOnly();
 }
}
