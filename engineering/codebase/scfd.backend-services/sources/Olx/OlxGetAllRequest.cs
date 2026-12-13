using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Represents an OLX.uz catalog read request: a category member or a catalog URL.</summary>
public sealed record OlxGetAllRequest : SourceGetAllRequest<OlxExternalCategoryType, OlxInternalCategoryType>;
