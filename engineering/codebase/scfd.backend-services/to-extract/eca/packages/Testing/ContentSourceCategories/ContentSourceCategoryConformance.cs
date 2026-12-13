using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Testing.Enums;

namespace WoD.Sdk.Beta.Be.Eca.Testing.ContentSourceCategories;

/// <summary>Provides the conformance suite every content source's category tests inherit, with ECA's values.</summary>
/// <typeparam name="TExternal">The source's external enum, marked <c>[AppendOnly]</c>.</typeparam>
/// <typeparam name="TInternal">The source's internal enum.</typeparam>
/// <remarks>Described in <c>to-extract/eca/packages/Testing/README.md</c>.</remarks>
public abstract class ContentSourceCategoryConformance<TExternal, TInternal> : EnumRouteMapConformance<TExternal, TInternal>
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    /// <inheritdoc />
    protected sealed override string RoutePattern => ContentSourceCategoryConstants.RoutePattern;

    /// <inheritdoc />
    protected sealed override string RoutePatternName => $"{nameof(ContentSourceCategoryConstants)}.{nameof(ContentSourceCategoryConstants.RoutePattern)}";

    /// <inheritdoc />
    protected sealed override int MaxTargetLevels => ContentSourceCategoryConstants.InternalLevels;

    /// <inheritdoc />
    protected sealed override EnumMapWording Wording { get; } = new("external", "internal", "category");

    /// <inheritdoc />
    protected sealed override IReadOnlyList<Type> SourceAttributes { get; } = [typeof(EnumRouteAttribute), typeof(RetiredAttribute), typeof(RetiredByAttribute)];

    /// <inheritdoc />
    protected sealed override IReadOnlyList<Type> TargetAttributes { get; } = [typeof(ParentAttribute), typeof(MapsFromAttribute)];
}
