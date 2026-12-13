using Nitrogen;
using CSNitrogen.Syntax;
namespace CSNitrogen.Parsing;
/// <summary>Historical source-local member restrictions; pairing, erasure and extension lookup are excluded.</summary>
internal static class CSharp3DeclarationPolicy
{
 internal static IReadOnlyList<ParseIssue> Check(SyntaxTree tree,Version version)
 {
  var issues=new List<ParseIssue>();if(version.Major<3)return issues;
  string Kind(int n)=>tree.Language!.GetKindName(tree.Kind(n));
  string Text(int n){var s=tree.Span(n);return tree.Text.Substring(s.Start,s.Length);}
  string ModifierName(int n)=>UnicodePolicy.TryNormalize(Text(n),version,true,out string name)?name:Text(n);
  int Ancestor(int n,params string[] names)
  {for(int p=tree.Parent(n);p>=0;p=tree.Parent(p))if(names.Contains(Kind(p),StringComparer.Ordinal))return p;return -1;}
  void Error(int n,string message)=>issues.Add(new("CSN2032",message,tree.Span(n),IssueCategory.Syntax));
  bool Has(SyntaxList<ModifierNode> modifiers,string value)
  {foreach(var m in modifiers)if(ModifierName(m.Index)==value)return true;return false;}
  SyntaxList<ModifierNode>? DeclarationModifiers(int owner) => Kind(owner) switch
  {
   "ClassDeclaration"=>ClassDeclarationNode.Create(tree,owner).Modifiers,
   "RecordDeclaration"=>RecordDeclarationNode.Create(tree,owner).Modifiers,
   "UnionDeclaration"=>UnionDeclarationNode.Create(tree,owner).Modifiers,
   _=>null
  };

  string? ExtendedPartialMethodError(MemberDeclarationNode member,MethodDeclarationNode method,int owner,bool partialOwner)
  {
   var modifiers=new HashSet<string>(StringComparer.Ordinal);
   foreach(var modifier in member.Modifiers)
    if(!modifiers.Add(ModifierName(modifier.Index)))return "A partial method modifier can occur only once.";

   if(!partialOwner || ModifierName(member.Modifiers[member.Modifiers.Count-1].Index)!="partial")
    return "A partial method requires a partial class, struct or interface and the partial modifier must be last.";
   if(method.NamePrefix.HasValue||method.NameExtension.HasValue||method.Name.Parts.Count!=1)
    return "A partial method cannot explicitly implement an interface member.";

   int accessCount=modifiers.Count(name=>name is "public" or "protected" or "internal" or "private");
   if(accessCount>1 && !(accessCount==2 && modifiers.Contains("protected") &&
     (modifiers.Contains("private")||modifiers.Contains("internal"))))
    return "These partial method accessibility modifiers cannot be combined.";
   if(modifiers.Any(name=>name is not ("partial" or "static" or "unsafe" or "async" or "readonly" or
     "public" or "protected" or "internal" or "private" or "new" or "virtual" or "sealed" or "override" or "extern")))
    return "This modifier is unavailable on a partial method.";

   bool isOverride=modifiers.Contains("override");
   bool isVirtual=modifiers.Contains("virtual");
   if(modifiers.Contains("sealed") && !isOverride)
    return "A sealed partial method must override another method.";
   if(isOverride && modifiers.Overlaps(["new","static","virtual"]))
    return "An overriding partial method cannot be new, static or virtual.";
   if(isVirtual && (accessCount==1 && modifiers.Contains("private") ||
     Kind(owner)!="InterfaceDeclaration" && (modifiers.Contains("static") || Kind(owner)=="StructDeclaration" ||
       (DeclarationModifiers(owner) is {} ownerModifiers && Has(ownerModifiers,"sealed")))))
    return "The virtual modifier is unavailable on this partial method.";

   bool returnsVoid=Text(method.Return.Index)=="void";
   if(method.Ref.HasValue && returnsVoid)return "A ref-returning partial method cannot return void.";
   if(modifiers.Contains("extern") && method.Body.Index>=0 && Text(method.Body.Index)!=";")
    return "An extern partial method cannot have a body.";
   if(accessCount>0)return null;

   if(!returnsVoid || method.Ref.HasValue || modifiers.Overlaps(["new","virtual","sealed","override","extern"]))
    return "This partial method requires explicit accessibility.";
   for(int i=method.Parameters.Index+1;i<tree.NodeCount&&tree.Span(i).Start<tree.Span(method.Parameters.Index).End;i++)
    if(Kind(i)=="FixedParameter")
    {
     var parameter=SyntaxView.Cast<FixedParameterNode>(tree,i);
     if(parameter.Mode.HasValue&&Text(parameter.Mode.Value.Index)=="out")
      return "A partial method with an out parameter requires explicit accessibility.";
    }
   return null;
  }

  for(int n=0;n<tree.NodeCount;n++)
  {
   string kind=Kind(n);
   if(kind=="FixedParameter")
   {
    var parameter=SyntaxView.Cast<FixedParameterNode>(tree,n);
    string mode=parameter.Mode.HasValue?Kind(parameter.Mode.Value.Index):"";
    bool trailingReceiver=mode is "InThisParameter" or "RefThisParameter" or "RefReadonlyThisParameter";
    if(!parameter.Receiver.HasValue&&!trailingReceiver)continue;
    bool byReference=version>=new Version(7,2)&&parameter.Mode.HasValue&&
     (trailingReceiver || mode is ("InParameter" or "RefReadonlyParameter") || Text(parameter.Mode.Value.Index) == "ref");
    int method=Ancestor(n,"MethodDeclaration","ConstructorDeclaration","DelegateDeclaration","IndexerDeclaration","OperatorDeclaration","CheckedOperatorDeclaration","CheckedConversionDeclaration","InterfaceMethod");
    if(method<0||Kind(method)!="MethodDeclaration"){Error(n,"An extension receiver requires a method declaration.");continue;}
    var declaration=SyntaxView.Cast<MethodDeclarationNode>(tree,method);
    int first=-1;for(int i=declaration.Parameters.Index+1;i<tree.NodeCount&&tree.Span(i).Start<tree.Span(declaration.Parameters.Index).End;i++)if(Kind(i)=="FixedParameter"){first=i;break;}
    int member=Ancestor(method,"MemberDeclaration");
    int owner=Ancestor(method,"ClassDeclaration","StructDeclaration","InterfaceDeclaration","RecordDeclaration","UnionDeclaration");
    bool valid=first==n&&(!parameter.Mode.HasValue||byReference)&&!(trailingReceiver&&parameter.Receiver.HasValue)&&
     !(byReference&&parameter.Default.HasValue)&&member>=0&&Has(SyntaxView.Cast<MemberDeclarationNode>(tree,member).Modifiers,"static")&&owner>=0&&Kind(owner)=="ClassDeclaration";
    if(valid)
    {
     var type=SyntaxView.Cast<ClassDeclarationNode>(tree,owner);
     valid=Has(type.Modifiers,"static")&&!type.TypeParameters.HasValue&&Ancestor(owner,"ClassDeclaration","StructDeclaration","InterfaceDeclaration","RecordDeclaration","UnionDeclaration")<0;
    }
    if(SyntaxView.TryCast<TypeSyntaxTypeReference>(tree,parameter.Type.Index,out var receiverType) &&
       receiverType.Ranks.Count==0 && Kind(receiverType.Element.Index) is "PointerTypeName" or "VoidPointerTypeName" or "FunctionPointerTypeName")valid=false;
    if(!valid)Error(n,version<new Version(7,2)
     ?"The receiver must be the first unmodified, non-pointer parameter of a static method in a non-generic, non-nested static class."
     :"The receiver must be the first non-pointer parameter of a static method in a non-generic, non-nested static class. A by-reference receiver requires one this modifier, " +
       (version.Major >= 12 ? "ref, in or ref readonly" : "ref or in") + " mode, and no default.");
   }
   if(kind=="MemberDeclaration")
   {
    var member=SyntaxView.Cast<MemberDeclarationNode>(tree,n);if(!Has(member.Modifiers,"partial"))continue;
    if(Kind(member.Body.Index)!="MethodDeclaration")continue; // Shared declaration policy rejects other owners.
    var method=SyntaxView.Cast<MethodDeclarationNode>(tree,member.Body.Index);
    int owner=Ancestor(n,"ClassDeclaration","StructDeclaration","InterfaceDeclaration","RecordDeclaration","UnionDeclaration");
    bool partialOwner=owner>=0 && Kind(owner) switch
    {
     "ClassDeclaration"=>Has(SyntaxView.Cast<ClassDeclarationNode>(tree,owner).Modifiers,"partial"),
     "StructDeclaration"=>Has(SyntaxView.Cast<StructDeclarationNode>(tree,owner).Modifiers,"partial"),
     "RecordDeclaration"=>Has(RecordDeclarationNode.Create(tree,owner).Modifiers,"partial"),
     "UnionDeclaration"=>Has(UnionDeclarationNode.Create(tree,owner).Modifiers,"partial"),
     "InterfaceDeclaration"=>version.Major>=8 && Has(InterfaceDeclarationNode.Create(tree,owner).Modifiers,"partial"),
     _=>false
    };
    if(version.Major>=9)
    {
     if(ExtendedPartialMethodError(member,method,owner,partialOwner) is {} error)Error(n,error);
     continue;
    }

    bool valid=partialOwner&&Text(method.Return.Index)=="void"&&ModifierName(member.Modifiers[member.Modifiers.Count-1].Index)=="partial";
    // Version5 main6891 adds async to method-modifier; partial methods do not exclude it (main6521).
    foreach(var m in member.Modifiers)
     if(ModifierName(m.Index) is not ("partial" or "static" or "unsafe")&&!(version.Major>=5&&Kind(m.Index)=="AsyncModifier"))valid=false;
    int partialCount=0;foreach(var m in member.Modifiers)if(ModifierName(m.Index)=="partial")partialCount++;if(partialCount!=1)valid=false;
    valid &= !method.NamePrefix.HasValue&&!method.NameExtension.HasValue&&method.Name.Parts.Count==1;
    for(int i=method.Parameters.Index+1;i<tree.NodeCount&&tree.Span(i).Start<tree.Span(method.Parameters.Index).End;i++)
     if(Kind(i)=="FixedParameter")
     {var p=SyntaxView.Cast<FixedParameterNode>(tree,i);if(p.Mode.HasValue&&Text(p.Mode.Value.Index)=="out")valid=false;}
    if(!valid && owner>=0 && Kind(owner)=="InterfaceDeclaration" && version.Major>=8)
     Error(n,"A historical interface partial method requires a partial interface, final partial modifier, void return, no access/virtual/extern modifiers, no explicit interface name and no out parameters.");
    else if(!valid)Error(n,"A historical partial method requires a partial class/struct, final partial modifier, void return, no access/virtual/extern modifiers, no explicit interface name and no out parameters.");
   }
   if(kind=="PropertyDeclaration")
   {
    var property=SyntaxView.Cast<PropertyDeclarationNode>(tree,n);int member=Ancestor(n,"MemberDeclaration");
    if(member<0)continue;var modifiers=SyntaxView.Cast<MemberDeclarationNode>(tree,member).Modifiers;
    if(Has(modifiers,"abstract")||Has(modifiers,"extern")||
       CSharpDeclarationPolicy.FindPartialPropertyModifier(tree,modifiers)>=0)continue;
    if(ExtendedInterfaceMemberInterfaceMemberExtension.Is(tree,tree.Parent(member))&&!Has(modifiers,"static"))continue;
    int semicolons = 0;
    bool hasInitAccessor = false;
    foreach (var accessor in property.Accessors)
    {
     if (Text(accessor.Body.Index) == ";") semicolons++;
     hasInitAccessor |= Text(accessor.Keyword.Index) == "init";
    }
    if (semicolons > 0 && semicolons < property.Accessors.Count &&
        CSharpDeclarationPolicy.HasFieldKeyword(tree)) continue;
    if (hasInitAccessor && semicolons > 0 && semicolons < property.Accessors.Count)
    {
     if (version.Major < 14) Error(n, "Mixing an accessor body with a field-backed accessor requires C# 14.");
     continue;
    }
    // ECMA-334 6 §14.7.4 adds read-only automatic properties: a lone get accessor with a semicolon body.
    bool readOnly=version.Major>=6&&semicolons==1&&property.Accessors.Count==1&&Text(property.Accessors[0].Keyword.Index)=="get";
    if (semicolons > 0 && !readOnly && (semicolons != 2 || property.Accessors.Count != 2))
    {
     if (hasInitAccessor) Error(n, "An automatically implemented property must have a get accessor.");
     else Error(n, version.Major >= 6
      ? "An automatic property requires a get accessor alone or get and set accessors, each with a semicolon body."
      : "A historical automatic property requires both get and set accessors, each with a semicolon body.");
    }
   }
  }
  return issues;
 }
}
