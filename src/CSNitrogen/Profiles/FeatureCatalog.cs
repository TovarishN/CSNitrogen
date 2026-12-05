using System.Security.Cryptography;
using System.Text.Json;
namespace CSNitrogen.Profiles;
public sealed record CoverageFeature(string Id, Version Introduced, string Classification, bool Reviewed, string Status);
/// <summary>Implemented production syntax only. Planned coverage is tracked separately in docs/coverage.</summary>
public static class FeatureCatalog
{
    public static IReadOnlyList<FeatureDefinition> Implemented { get; } = Array.AsReadOnly(new[] {
        new FeatureDefinition("csharp7.default-literals", Array.AsReadOnly(new[]{"csharp2.default-values"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/DefaultLiterals.ngr"})) { Introduced=new(7,1) },
        new FeatureDefinition("csharp7.event-expression-bodies", Array.AsReadOnly(new[]{"csharp6.expression-bodies"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/EventExpressionBodies.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp7.local-functions", Array.AsReadOnly(new[]{"baseline.statements","csharp2.generics","csharp6.expression-bodies"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/LocalFunctions.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp7.unsafe-local-functions", Array.AsReadOnly(new[]{"csharp7.local-functions","baseline.unsafe-syntax"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/UnsafeLocalFunctions.ngr"})) { Introduced=new(7,0) },
        new FeatureDefinition("csharp7.async-local-functions", Array.AsReadOnly(new[]{"csharp7.local-functions","csharp5.async-functions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AsyncLocalFunctions.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp7.ref-returns-and-locals", Array.AsReadOnly(new[]{"csharp3.lambdas","csharp6.expression-bodies"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RefReturns.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp7.out-variables", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/OutVariables.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp7.tuples", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Tuples.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp7.nullable-tuples", Array.AsReadOnly(new[]{"csharp7.tuples","csharp2.nullable-values"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullableTuples.ngr"})) { Introduced=new(7,0) },
        new FeatureDefinition("csharp7.deconstruction", Array.AsReadOnly(new[]{"csharp7.tuples","baseline.statements"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Deconstruction.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp7.pattern-matching", Array.AsReadOnly(new[]{"baseline.expressions","baseline.statements"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/PatternMatching.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp72.in-parameters", Array.AsReadOnly(new[]{"csharp2.anonymous-methods","csharp3.extension-receivers"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/InParameters.ngr"})) { Introduced=new(7,2), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp72.readonly-references", Array.AsReadOnly(new[]{"csharp7.ref-returns-and-locals"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ReadonlyReferences.ngr"})) { Introduced=new(7,2), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp72.ref-conditionals", Array.AsReadOnly(new[]{"csharp7.ref-returns-and-locals"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RefConditionals.ngr"})) { Introduced=new(7,2), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks","generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp72.ref-struct-declarations", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RefStructDeclarations.ngr"})) { Introduced=new(7,2), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp73.ref-reassignment", Array.AsReadOnly(new[]{"csharp7.ref-returns-and-locals"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RefReassignment.ngr"})) { Introduced=new(7,3), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp73.unmanaged-constraint", Array.AsReadOnly(new[]{"csharp2.generics"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/UnmanagedConstraints.ngr"})) { Introduced=new(7,3) },
        new FeatureDefinition("csharp73.stackalloc-initializers", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/StackAllocationInitializers.ngr"})) { Introduced=new(7,3), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.null-coalescing-assignment", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullCoalescingAssignment.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.index-from-end", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/IndexFromEnd.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.range-expressions", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RangeExpressions.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.record-declarations", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RecordDeclarations.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp10.extended-property-patterns", Array.AsReadOnly(new[]{"csharp8.recursive-patterns"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ExtendedPropertyPatterns.ngr"})) { Introduced=new(10,0) },
        new FeatureDefinition("csharp10.mixed-deconstruction", Array.AsReadOnly(new[]{"csharp7.deconstruction"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/MixedDeconstruction.ngr"})) { Introduced=new(10,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp10.record-kinds", Array.AsReadOnly(new[]{"csharp9.record-declarations"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RecordKinds.ngr"})) { Introduced=new(10,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp10.sealed-record-tostring", Array.AsReadOnly(new[]{"csharp9.record-declarations"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(10,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp10.lambda-headers", Array.AsReadOnly(new[]{"csharp3.object-initializers","csharp5.async-functions","csharp7.ref-returns-and-locals","csharp9.static-anonymous-functions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ExtendedLambdaHeaders.ngr"})) { Introduced=new(10,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp10.struct-constructors-and-initializers", Array.AsReadOnly(new[]{"baseline.members","csharp6.property-initializers"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(10,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks","csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp10.file-scoped-namespaces", Array.AsReadOnly(new[]{"baseline.namespace-declarations"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/FileScopedNamespaces.ngr"})) { Introduced=new(10,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp10.global-using-directives", Array.AsReadOnly(new[]{"baseline.namespace-declarations"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/GlobalUsingDirectives.ngr"})) { Introduced=new(10,0) },
        new FeatureDefinition("csharp9.with-expressions", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/WithExpressions.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.function-pointers", Array.AsReadOnly(new[]{"baseline.unsafe-syntax"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/FunctionPointers.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.extended-partial-methods", Array.AsReadOnly(new[]{"csharp3.partial-methods"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ExtendedPartialMethods.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.logical-patterns", Array.AsReadOnly(new[]{"csharp9.parenthesized-patterns","csharp9.relational-patterns","csharp9.type-patterns"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/LogicalPatterns.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.parenthesized-patterns", Array.AsReadOnly(new[]{"csharp8.recursive-patterns"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ParenthesizedPatterns.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.relational-patterns", Array.AsReadOnly(new[]{"csharp8.recursive-patterns"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RelationalPatterns.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.type-patterns", Array.AsReadOnly(new[]{"csharp2.generics","csharp8.recursive-patterns"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/TypePatterns.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.top-level-statements", Array.AsReadOnly(new[]{"baseline.namespace-declarations"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/TopLevelStatements.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks","csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp9.static-anonymous-functions", Array.AsReadOnly(new[]{"csharp3.lambdas"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/StaticAnonymousFunctions.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks","csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp9.extern-local-functions", Array.AsReadOnly(new[]{"csharp8.static-local-functions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ExternLocalFunctions.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks","csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp9.local-function-attributes", Array.AsReadOnly(new[]{"csharp7.local-functions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/LocalFunctionAttributes.ngr"})) { Introduced=new(9,0) },
        new FeatureDefinition("csharp9.init-accessors", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/InitAccessors.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp9.target-typed-new", Array.AsReadOnly(new[]{"csharp3.object-initializers"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/TargetTypedNew.ngr"})) { Introduced=new(9,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.switch-expressions", Array.AsReadOnly(new[]{"csharp8.recursive-patterns"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/SwitchExpressions.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks","csharp7.throw-expression-contexts"}) },
        new FeatureDefinition("csharp8.recursive-patterns", Array.AsReadOnly(new[]{"csharp7.pattern-matching","csharp7.tuples"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/RecursivePatterns.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.nullable-reference-annotations", Array.AsReadOnly(new[]{"csharp2.nullable-values"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullableReferenceTypes.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.nullable-unsafe-types", Array.AsReadOnly(new[]{"csharp8.nullable-reference-annotations","baseline.unsafe-syntax"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullableReferenceUnsafe.ngr"})) { Introduced=new(8,0) },
        new FeatureDefinition("csharp8.nullable-reference-constraints", Array.AsReadOnly(new[]{"csharp2.nullable-values","csharp2.generics"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullableReferenceConstraints.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.null-forgiving", Array.AsReadOnly(new[]{"csharp2.generics"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullForgiving.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.nullable-directives", Array.AsReadOnly(new[]{"baseline.conditional-compilation"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"csharp1-preprocessing"}) },
        new FeatureDefinition("csharp8.default-interface-members", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/DefaultInterfaceMembers.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.readonly-members", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ReadonlyAccessorModifiers.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.alternate-verbatim-interpolation", Array.AsReadOnly(new[]{"csharp6.interpolated-strings"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AlternateVerbatimInterpolation.ngr"})) { Introduced=new(8,0) },
        new FeatureDefinition("csharp8.static-local-functions", Array.AsReadOnly(new[]{"csharp7.local-functions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/StaticLocalFunctions.ngr"})) { Introduced=new(8,0) },
        new FeatureDefinition("csharp8.static-unsafe-local-functions", Array.AsReadOnly(new[]{"csharp8.static-local-functions","csharp7.unsafe-local-functions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/StaticUnsafeLocalFunctions.ngr"})) { Introduced=new(8,0) },
        new FeatureDefinition("csharp8.using-declarations", Array.AsReadOnly(new[]{"baseline.statements"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/UsingDeclarations.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp8.await-using", Array.AsReadOnly(new[]{"csharp8.using-declarations","csharp5.await-expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AwaitUsing.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp8.await-foreach", Array.AsReadOnly(new[]{"baseline.statements","csharp5.await-expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AwaitForeach.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp8.await-foreach-deconstruction", Array.AsReadOnly(new[]{"csharp8.await-foreach","csharp7.deconstruction"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AwaitForeachDeconstruction.ngr"})) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp8.async-iterators", Array.AsReadOnly(new[]{"csharp2.iterators","csharp5.async-functions"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(8,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp7.throw-expressions", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ThrowExpressions.ngr"})) { Introduced=new(7,0), Policies=Array.AsReadOnly(new[]{"csharp7.throw-expression-contexts"}) },
        new FeatureDefinition("csharp7.numeric-literals", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NumericLiterals.ngr"})) { Introduced=new(7,0) },
        new FeatureDefinition("csharp7.non-trailing-named-arguments", Array.AsReadOnly(new[]{"csharp4.named-arguments"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NonTrailingNamedIndexArguments.ngr"})) { Introduced=new(7,2), Policies=Array.AsReadOnly(new[]{"csharp4.source-context-checks"}) },
        new FeatureDefinition("csharp7.private-protected-accessibility", Array.AsReadOnly(new[]{"csharp2.declaration-forms"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/PrivateProtectedAccessors.ngr"})) { Introduced=new(7,2), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp7.leading-digit-separators", Array.AsReadOnly(new[]{"csharp7.numeric-literals"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/LeadingDigitSeparators.ngr"})) { Introduced=new(7,2) },
        new FeatureDefinition("csharp6.enum-base-type-names", Array.AsReadOnly(new[]{"baseline.members","baseline.names-and-types"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/EnumBaseTypeNames.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.interpolated-strings", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/InterpolatedStrings.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.null-conditional", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullConditional.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.nameof", Array.AsReadOnly(new[]{"baseline.expressions","csharp2.generics","csharp2.alias-qualification"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NameofExpressions.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.exception-filters", Array.AsReadOnly(new[]{"baseline.statements"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ExceptionFilters.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.using-static", Array.AsReadOnly(new[]{"baseline.namespace-declarations"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/UsingStatic.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.property-initializers", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/PropertyInitializers.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.expression-bodies", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ExpressionBodies.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.index-initializers", Array.AsReadOnly(new[]{"csharp3.object-initializers"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/IndexInitializers.ngr"})) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp6.source-context-checks"}) },
        new FeatureDefinition("csharp6.await-in-catch-finally", Array.AsReadOnly(new[]{"csharp5.await-expressions"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp6.read-only-auto-properties", Array.AsReadOnly(new[]{"csharp3.auto-properties"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(6,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp5.async-functions", Array.AsReadOnly(new[]{"baseline.members","csharp2.anonymous-methods","csharp3.lambdas"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AsyncFunctions.ngr"})) { Introduced=new(5,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp5.await-expressions", Array.AsReadOnly(new[]{"baseline.expressions","foundation.empty-classes"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AwaitExpressions.ngr"})) { Introduced=new(5,0), Policies=Array.AsReadOnly(new[]{"csharp5.source-context-checks"}) },
        new FeatureDefinition("csharp4.generic-disambiguation", Array.AsReadOnly(new[]{"csharp2.generics"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/GenericFollowersFourth.ngr"})) { Introduced=new(4,0) },
        new FeatureDefinition("csharp4.named-arguments", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NamedArguments.ngr"})) { Introduced=new(4,0), Policies=Array.AsReadOnly(new[]{"csharp4.source-context-checks"}) },
        new FeatureDefinition("csharp4.optional-parameters", Array.AsReadOnly(new[]{"baseline.attributes"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/OptionalParameters.ngr"})) { Introduced=new(4,0), Policies=Array.AsReadOnly(new[]{"csharp4.source-context-checks"}) },
        new FeatureDefinition("csharp4.variance", Array.AsReadOnly(new[]{"csharp2.generics"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Variance.ngr"})) { Introduced=new(4,0), Policies=Array.AsReadOnly(new[]{"csharp4.source-context-checks"}) },
        new FeatureDefinition("csharp3.object-initializers", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ObjectInitializers.ngr"})) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp3.anonymous-types", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AnonymousTypes.ngr"})) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp3.implicit-arrays", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ImplicitArrays.ngr"})) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp3.extension-receivers", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/ExtensionReceivers.ngr"})) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp3.partial-methods", Array.AsReadOnly(new[]{"csharp2.declaration-forms"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp3.auto-properties", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp3.generic-disambiguation", Array.AsReadOnly(new[]{"csharp2.generics"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/GenericFollowersThird.ngr"})) { Introduced=new(3,0) },
        new FeatureDefinition("csharp3.lambdas", Array.AsReadOnly(new[]{"baseline.expressions","baseline.statements","csharp2.anonymous-methods"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Core.ngr","Grammars/Lambdas.ngr"})) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp3.queries", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Queries.ngr"})) { Introduced=new(3,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp2.generics", Array.AsReadOnly(new[]{"baseline.names-and-types","baseline.expressions","baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Generics.ngr"})) { Introduced=new(2,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp2.nullable-values", Array.AsReadOnly(new[]{"baseline.names-and-types","baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NullableValues.ngr"})) { Introduced=new(2,0) },
        new FeatureDefinition("csharp2.anonymous-methods", Array.AsReadOnly(new[]{"baseline.expressions","baseline.attributes","baseline.statements"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Core.ngr","Grammars/AnonymousMethods.ngr"})) { Introduced=new(2,0) },
        new FeatureDefinition("csharp2.iterators", Array.AsReadOnly(new[]{"baseline.statements","baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Iterators.ngr"})) { Introduced=new(2,0) },
        new FeatureDefinition("csharp2.default-values", Array.AsReadOnly(new[]{"baseline.expressions","baseline.names-and-types"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/DefaultValues.ngr"})) { Introduced=new(2,0) },
        new FeatureDefinition("csharp2.declaration-forms", Array.AsReadOnly(new[]{"baseline.members","baseline.attributes"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/DeclarationForms.ngr"})) { Introduced=new(2,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp2.alias-qualification", Array.AsReadOnly(new[]{"baseline.names-and-types","baseline.namespace-declarations"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/AliasQualification.ngr"})) { Introduced=new(2,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp2.pragmas", Array.AsReadOnly(new[]{"baseline.conditional-compilation"}), Array.Empty<string>(), Array.Empty<string>()) { Introduced=new(2,0), Policies=Array.AsReadOnly(new[]{"csharp1-preprocessing"}) },
        new FeatureDefinition("csharp2.generic-unsafe", Array.AsReadOnly(new[]{"csharp2.generics","baseline.unsafe-syntax"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/GenericUnsafe.ngr"})) { Introduced=new(2,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("csharp2.fixed-buffers", Array.AsReadOnly(new[]{"baseline.members","baseline.unsafe-syntax"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/FixedBuffers.ngr"})) { Introduced=new(2,0), Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("foundation.empty-classes", Array.AsReadOnly(new[]{"baseline.unicode-identifiers"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Core.ngr","Grammars/Declarations.ngr"})),
        new FeatureDefinition("baseline.unicode-identifiers", Array.Empty<string>(), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Lexical.ngr"})) { Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("baseline.escaped-identifiers", Array.Empty<string>(), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Lexical.ngr"})) { Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("baseline.numeric-literals", Array.Empty<string>(), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Lexical.ngr"})),
        new FeatureDefinition("baseline.character-literals", Array.Empty<string>(), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Lexical.ngr"})),
        new FeatureDefinition("baseline.regular-strings", Array.Empty<string>(), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Lexical.ngr"})),
        new FeatureDefinition("baseline.verbatim-strings", Array.Empty<string>(), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Lexical.ngr"})),
        new FeatureDefinition("baseline.trivia", Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>()) { Policies=Array.AsReadOnly(new[]{"csharp-trivia"}) },
        new FeatureDefinition("baseline.conditional-compilation", Array.AsReadOnly(new[]{"baseline.unicode-identifiers"}), Array.Empty<string>(), Array.Empty<string>()) { Policies=Array.AsReadOnly(new[]{"csharp1-preprocessing"}) },
        new FeatureDefinition("baseline.location-directives", Array.AsReadOnly(new[]{"baseline.unicode-identifiers"}), Array.Empty<string>(), Array.Empty<string>()) { Policies=Array.AsReadOnly(new[]{"csharp1-preprocessing"}) },
        new FeatureDefinition("baseline.diagnostic-directives", Array.AsReadOnly(new[]{"baseline.unicode-identifiers"}), Array.Empty<string>(), Array.Empty<string>()) { Policies=Array.AsReadOnly(new[]{"csharp1-preprocessing"}) },
        new FeatureDefinition("baseline.names-and-types", Array.AsReadOnly(new[]{"baseline.unicode-identifiers"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/NamesTypes.ngr"})),
        new FeatureDefinition("baseline.expressions", Array.AsReadOnly(new[]{"baseline.names-and-types","baseline.numeric-literals"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Expressions.ngr"})) { Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("baseline.statement-expressions", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Statements.ngr"})) { Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("baseline.statements", Array.AsReadOnly(new[]{"baseline.statement-expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Statements.ngr"})),
        new FeatureDefinition("baseline.attributes", Array.AsReadOnly(new[]{"baseline.expressions"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Attributes.ngr","Grammars/GlobalTargetsCurrent.ngr"})) { Policies=Array.AsReadOnly(new[]{"attribute-argument-order","attribute-target-recognition"}) },
        new FeatureDefinition("baseline.members", Array.AsReadOnly(new[]{"baseline.attributes","baseline.statements"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Core.ngr","Grammars/Declarations.ngr"})) { Policies=Array.AsReadOnly(new[]{"generated-syntax-context-checks"}) },
        new FeatureDefinition("baseline.namespace-declarations", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/CompilationUnits.ngr"})),
        new FeatureDefinition("baseline.unsafe-syntax", Array.AsReadOnly(new[]{"baseline.members"}), Array.Empty<string>(), Array.AsReadOnly(new[]{"Grammars/Unsafe.ngr"})),
    });
    private sealed record Snapshot(IReadOnlyList<CoverageFeature> Inventory, string Identity,
        IReadOnlyList<CoverageMapping> Mappings,IReadOnlyList<string> KnownPolicies,
        IReadOnlyDictionary<string,string[]> Factories,IReadOnlyDictionary<int,Lazy<bool>> Reviewed,IReadOnlyDictionary<int,IReadOnlyList<string>> Modules);
    public static IReadOnlyList<CoverageMapping> CoverageMappings => Coverage.Value.Mappings;
    internal static IReadOnlyList<string> KnownPolicies => Coverage.Value.KnownPolicies;
    internal static IReadOnlyList<string> FactoryGrammars(string name) => Coverage.Value.Factories.TryGetValue(name,out var g)?g:Array.Empty<string>();
    /// <summary>Major versions with an independent admission guard, in directed predecessor order.</summary>
    internal static readonly IReadOnlyList<int> AdmittedMajors=Array.AsReadOnly(new[]{1,2,3,4,5,6});
    /// <summary>Whether the major's guard admits its snapshot; evaluated only when that major is resolved.</summary>
    internal static bool SourceReviewedFor(int major) => Coverage.Value.Reviewed.TryGetValue(major,out var reviewed)&&reviewed.Value;
    /// <summary>The module names the major's approved ledger records for its factory.</summary>
    internal static IReadOnlyList<string> ModulesFor(int major) => Coverage.Value.Modules.TryGetValue(major,out var modules)?modules:Array.Empty<string>();
    private static readonly Lazy<Snapshot> Coverage = new(LoadCoverage);
    public static IReadOnlyList<CoverageFeature> Inventory => Coverage.Value.Inventory;
    public static string CoverageIdentity => Coverage.Value.Identity;
    private static Snapshot LoadCoverage()
    {
        var assembly = typeof(FeatureCatalog).Assembly;
        var inputs=new List<KeyValuePair<string,byte[]>>();
        byte[] Read(string name)
        {
            using var stream = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException("Missing coverage resource: " + name);
            using var buffer = new MemoryStream(); stream.CopyTo(buffer);
            var bytes = buffer.ToArray(); inputs.Add(new(name,bytes)); return bytes;
        }
        var inventory = Read("CSNitrogen.coverage.json");
        Read("CSNitrogen.dependencies.json");
        var composition=Read("CSNitrogen.composition.json");
        var reference=Read("CSNitrogen.reference-policy.json");
        var fourthGate=Read("CSNitrogen.csharp4-coverage-gate.json");
        var fifthGate=Read("CSNitrogen.csharp5-coverage-gate.json");
        var sixthGate=Read("CSNitrogen.csharp6-coverage-gate.json");
        if (assembly.GetManifestResourceInfo(CSharp6CoverageContract.ApprovalResource) is not null)
            Read(CSharp6CoverageContract.ApprovalResource);
        var thirdReference=Read("CSNitrogen.csharp3-reference-policy.json");var thirdIndex=Read("CSNitrogen.csharp3-standard-index.json");
        var thirdCrosswalk=Read("CSNitrogen.csharp3-standard-crosswalk.json");var thirdGate=Read("CSNitrogen.csharp3-coverage-gate.json");
        var secondReference=Read("CSNitrogen.csharp2-reference-policy.json");var secondIndex=Read("CSNitrogen.csharp2-standard-index.json");
        var secondGate=Read("CSNitrogen.csharp2-coverage-gate.json");var secondCrosswalk=Read("CSNitrogen.csharp2-standard-crosswalk.json");
        var gate=Read("CSNitrogen.csharp1-coverage-gate.json");
        var index=Read("CSNitrogen.csharp1-standard-index.json");
        var crosswalk=Read("CSNitrogen.csharp1-standard-crosswalk.json");
        foreach(var name in assembly.GetManifestResourceNames().Where(n=>n.StartsWith("CSNitrogen.grammar.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.source.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.review.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp3-review.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp3-evidence.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp4-artifact.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp4-review.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp4-evidence.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp5-artifact.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp5-review.",StringComparison.Ordinal)||n.StartsWith("CSNitrogen.csharp5-evidence.",StringComparison.Ordinal)||CSharp6CoverageContract.IsEvidenceResource(n)))Read(name);
        using var document = JsonDocument.Parse(inventory);
        var entries = document.RootElement.GetProperty("features").EnumerateArray().Select(f => new CoverageFeature(
            f.GetProperty("id").GetString()!, Version.Parse(f.GetProperty("introduced").GetString()!),
            f.GetProperty("classification").GetString()!, f.GetProperty("reviewed").GetBoolean(),
            f.GetProperty("status").GetString()!)).OrderBy(f => f.Id,StringComparer.Ordinal).ToArray();
        using var config=JsonDocument.Parse(composition);using var ledger=JsonDocument.Parse(gate);
        using var source=JsonDocument.Parse(index);using var map=JsonDocument.Parse(crosswalk);using var primary=JsonDocument.Parse(reference);
        var mappings=document.RootElement.GetProperty("features").EnumerateArray().Where(f=>f.TryGetProperty("coverage",out _)).Select(f=>
        {
            var coverage=f.GetProperty("coverage");
            return new CoverageMapping(f.GetProperty("id").GetString()!,
                Array.AsReadOnly(coverage.GetProperty("capabilities").EnumerateArray().Select(c=>c.GetString()!).ToArray()),
                Array.AsReadOnly(coverage.GetProperty("policies").EnumerateArray().Select(c=>c.GetString()!).ToArray()));
        }).OrderBy(m=>m.InventoryId,StringComparer.Ordinal).ToArray();
        var factories=config.RootElement.GetProperty("languages").EnumerateArray().ToDictionary(l=>l.GetProperty("name").GetString()!,l=>l.GetProperty("grammars").EnumerateArray().Select(g=>g.GetString()!).ToArray(),StringComparer.Ordinal);
        IReadOnlyList<string> FactoryModules(byte[] ledgerBytes,bool historical)
        {
            using var parsed=JsonDocument.Parse(ledgerBytes);
            var names=historical?parsed.RootElement.GetProperty("modules").EnumerateArray().Select(m=>m.GetProperty("module").GetString()!)
                :parsed.RootElement.GetProperty("factory").GetProperty("modules").EnumerateArray().Select(x=>x.GetString()!);
            return Array.AsReadOnly(names.ToArray());
        }
        var known=ledger.RootElement.GetProperty("policyGroups").EnumerateObject().Select(p=>p.Name).Concat(["unicode-3.0-bmp","unicode-4.0-scalar","unicode-current-bmp","csharp4.source-context-checks","csharp5.source-context-checks","csharp6.source-context-checks","csharp7.throw-expression-contexts"]).Order(StringComparer.Ordinal).ToArray();
        var sourceInputs=inputs.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        // Each guard requires its actually admitted predecessor; later guards run only when their major is resolved.
        bool first=CoverageContract.Reviewed(ledger.RootElement,map.RootElement,source.RootElement,primary.RootElement,config.RootElement);
        var second=new Lazy<bool>(()=>CSharp2CoverageContract.Reviewed(secondGate,secondIndex,secondCrosswalk,secondReference,composition,sourceInputs));
        var third=new Lazy<bool>(()=>CSharp3CoverageContract.Reviewed(thirdGate,thirdIndex,thirdCrosswalk,thirdReference,composition,sourceInputs,second.Value));
        var fourth=new Lazy<bool>(()=>CSharp4CoverageContract.Reviewed(fourthGate,composition,sourceInputs,third.Value));
        var fifth=new Lazy<bool>(()=>CSharp5CoverageContract.Reviewed(fifthGate,composition,sourceInputs,fourth.Value));
        var sixth=new Lazy<bool>(()=>CSharp6CoverageContract.Reviewed(sixthGate,sourceInputs,fifth.Value));
        var reviewed=new Dictionary<int,Lazy<bool>>{[1]=new(()=>first),[2]=second,[3]=third,[4]=fourth,[5]=fifth,[6]=sixth};
        var modules=new Dictionary<int,IReadOnlyList<string>>{[1]=FactoryModules(gate,true),[2]=FactoryModules(secondGate,false),[3]=FactoryModules(thirdGate,false),[4]=FactoryModules(fourthGate,false),[5]=FactoryModules(fifthGate,false),[6]=CSharp6CoverageContract.ReadFactoryModules(sixthGate)};
        return new(Array.AsReadOnly(entries),CoverageHash.Compute(inputs),Array.AsReadOnly(mappings),Array.AsReadOnly(known),factories,reviewed,modules);
    }
}
