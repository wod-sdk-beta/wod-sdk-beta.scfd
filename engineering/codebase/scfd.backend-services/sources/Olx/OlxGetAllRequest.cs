using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Represents a catalog read of OLX.uz: what picks <see cref="OlxSourceCollectionBroker"/> from the
/// container.</summary>
/// <remarks>It adds no filter of its own yet. Exactly one of Category or Url is set: a category is a constant of
/// <see cref="OlxExternalCategories"/> and takes an optional Region slug, such as <c>tashkent</c>; a URL carries its own
/// filters.</remarks>
public sealed record OlxGetAllRequest : SourceGetAllRequest;
