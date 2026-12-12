using System.Globalization;
using CSNitrogen.Syntax;
using Nitrogen;
namespace CSNitrogen.Parsing;

/// <summary>Sixth-edition source-local restrictions (ECMA-334 6th edition); no binding, conversion or evaluation.</summary>
internal static class CSharp6ContextPolicy
{
 /// <summary>The one tie the sixth-edition contract accepts: a nameof expression and the invocation of a simple name nameof (§11.7.20).</summary>
 internal static bool SanctionedAmbiguity(SyntaxTree tree,int node)
 {
  if(node<0||node>=tree.NodeCount||tree.Kind(node)!=SyntaxKinds.Ambiguous||tree.ChildCount(node)!=2)return false;
  string a=tree.Language!.GetKindName(tree.Kind(tree.Child(node,0))),b=tree.Language!.GetKindName(tree.Kind(tree.Child(node,1)));
  return (a,b) is ("NameofExpression","NameofInvocation") or ("NameofInvocation","NameofExpression");
 }
 internal static IReadOnlyList<ParseIssue> Check(SyntaxTree tree,Version version)
 {
  if(version.Major<6)return Array.Empty<ParseIssue>();
  var issues=new List<ParseIssue>();
  string Kind(int n)=>tree.Language!.GetKindName(tree.Kind(n));
  string Text(int n){var s=tree.Span(n);return tree.Text.Substring(s.Start,s.Length);}
  void Error(string code,int n,string message)=>issues.Add(new(code,message,tree.Span(n),IssueCategory.Syntax));
  bool Static(int member)
  {if(member<0)return false;foreach(var modifier in SyntaxView.Cast<MemberDeclarationNode>(tree,member).Modifiers)if(Text(modifier.Index)=="static")return true;return false;}
  int Ancestor(int n,params string[] kinds)
  {for(int p=tree.Parent(n);p>=0;p=tree.Parent(p))if(kinds.Contains(Kind(p),StringComparer.Ordinal))return p;return -1;}
  // §11.7.3: a format colon is recognised when it is not nested in any bracket within the interpolation, so an
  // unparenthesized conditional's colon would start the format and leave its condition incomplete. One in-order walk
  // per interpolation tracks bracket depth over its own tokens; nested interpolations are walked separately.
  static bool IsFormatWhitespace(char value) => char.IsWhiteSpace(value) || value=='\uFEFF';

  static bool EndsWithFormatWhitespace(ReadOnlySpan<char> text)
  {
   if(text.IsEmpty)return false;
   if(IsFormatWhitespace(text[^1]))return true;
   int slash=text.LastIndexOf('\\');
   if(slash<0||slash==text.Length-1)return false;
   int start=slash;
   while(start>0&&text[start-1]=='\\')start--;
   if(((slash-start)&1)!=0)return false;

   var escape=text[(slash+1)..];
   if(escape.Length==1)return escape[0] is 'f' or 'n' or 'r' or 't' or 'v';
   var digits=escape[1..];
   bool validWidth=escape[0] switch
   {
    'u'=>digits.Length==4,
    'U'=>digits.Length==8,
    'x'=>digits.Length is >=1 and <=4,
    _=>false
   };
   return validWidth&&uint.TryParse(digits,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out uint scalar)
       &&scalar<=char.MaxValue&&IsFormatWhitespace((char)scalar);
  }
  static bool IsInterpolation(string kind) => kind is "Interpolation" or "EscapeInterpolation";
  void CheckInterpolation(int interpolation)
  {
   if(EscapeInterpolationNode.Is(tree,interpolation)&&tree.ChildCount(interpolation)>=3)
   {
    var format=EscapeInterpolationNode.Create(tree,interpolation).Format;
    if(format.HasValue&&EndsWithFormatWhitespace(tree.GetText(format.Value.Index)))
     Error("CSN2062",format.Value.Index,"An interpolation format cannot end with whitespace.");
   }

   var unnested=new List<int>();int depth=0;
   void Walk(int node)
   {
    if(Kind(node) is "RawStringExpression" or "Utf8RawStringExpression" or "RawInterpolatedStringExpression")return;
    int count=tree.ChildCount(node);
    if(count==0)
    {
     var s=tree.Span(node);
     if(s.Length!=1)return;
     char c=tree.Text[s.Start];
     if(c is '(' or '[' or '{')depth++;
     else if(c is ')' or ']' or '}')depth--;
     else if(c==':'&&depth==0&&tree.Parent(node) is int owner&&owner>=0&&Kind(owner) is "ConditionalExpression" or "ConditionalExpressionWithElementAccess" or "RefConditionalExpression")unnested.Add(owner);
     return;
    }
    for(int i=0;i<count;i++){int child=tree.Child(node,i);if(child!=SyntaxTree.NoNode&&!IsInterpolation(Kind(child)))Walk(child);}
   }
   Walk(interpolation);
   var set=unnested.ToHashSet();
   foreach(int conditional in unnested)
   {
    bool outerReported=false;
    for(int p=tree.Parent(conditional);p>=0&&p!=interpolation;p=tree.Parent(p))if(set.Contains(p)){outerReported=true;break;}
    if(!outerReported)Error("CSN2062",conditional,"An unparenthesized conditional expression in an interpolation: its colon begins the format specifier.");
   }
  }
  for(int n=0;n<tree.NodeCount;n++)
  {
   string kind=Kind(n);
   if(IsInterpolation(kind))CheckInterpolation(n);
   else if(kind=="PropertyInitializer")
   {
    // §14.7.4: only an automatically implemented property (every accessor body a semicolon, not abstract or extern) has an initializer.
    int property=Ancestor(n,"PropertyDeclaration"),member=Ancestor(n,"MemberDeclaration");
    if(property<0)continue;
    if(member>=0 && CSharpDeclarationPolicy.FindPartialPropertyModifier(tree,
         MemberDeclarationNode.Create(tree,member).Modifiers)>=0)continue;
    var declaration=PropertyDeclarationNode.Create(tree,property);
    bool hasFieldKeyword=CSharpDeclarationPolicy.HasFieldKeyword(tree);
    bool automatic=true;
    if(hasFieldKeyword)automatic=CSharpDeclarationPolicy.HasBackingStorage(tree,declaration);
    else foreach(var accessor in declaration.Accessors)if(Text(accessor.Body.Index)!=";")automatic=false;
    if(member>=0)foreach(var modifier in SyntaxView.Cast<MemberDeclarationNode>(tree,member).Modifiers)if(Text(modifier.Index) is "abstract" or "extern")automatic=false;
    if(!automatic)Error("CSN2060",n,hasFieldKeyword ? "A property initializer requires a backing field."
        : "A property initializer requires an automatically implemented property that is neither abstract nor extern.");
    // §14.7.4 applies the initializer to the backing field, and §15.4.8 forbids instance field initializers in structs.
    else if(version.Major<10&&Ancestor(n,"ClassDeclaration","StructDeclaration","InterfaceDeclaration","RecordDeclaration") is int type&&type>=0&&Kind(type)=="StructDeclaration"&&!Static(member))
     issues.Add(new("CSN2063","Struct instance property initializers require C# 10.",
      tree.Span(n),IssueCategory.UnavailableFeature));
   }
   else if(kind=="ExpressionBody")
   {
    // §14.6.1, §14.10, §14.11: methods, operators and conversion operators only in the sixth edition.
    int owner=Ancestor(n,"MethodDeclaration","OperatorDeclaration","ConversionDeclaration","ConstructorDeclaration","DestructorDeclaration","Accessor");
    // C# 7.0 adds these expression bodies; later profiles are not restricted here.
    if(version.Major==6&&owner>=0&&Kind(owner) is "ConstructorDeclaration" or "DestructorDeclaration" or "Accessor")
     Error("CSN2061",n,"Constructors, finalizers and accessors cannot have expression bodies in C# 6.");
   }
  }
  return issues.AsReadOnly();
 }
}
