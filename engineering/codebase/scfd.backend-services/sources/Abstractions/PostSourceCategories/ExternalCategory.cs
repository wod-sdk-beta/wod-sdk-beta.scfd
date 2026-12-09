namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Declares one category of a source's own tree: its enum member and the route of its listing page.</summary>
/// <typeparam name="TCategory">The registry's external category enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <param name="Category">The enum member that names the category.</param>
/// <param name="Route">The relative path of the category's page on the source's host, such as
/// <c>/nedvizhimost/kvartiry/</c>.</param>
public sealed record ExternalCategory<TCategory>(TCategory Category, string Route)
    where TCategory : struct, Enum;
