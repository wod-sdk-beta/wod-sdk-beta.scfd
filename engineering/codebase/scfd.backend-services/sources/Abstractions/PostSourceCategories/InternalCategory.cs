namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Declares one category of a registry's own curated tree: its enum member and its parent.</summary>
/// <typeparam name="TCategory">The registry's internal category enum, such as <c>OlxInternalCategoryType</c>.</typeparam>
/// <param name="Category">The enum member that names the category.</param>
/// <param name="Parent">The parent's member; null for a top category.</param>
public sealed record InternalCategory<TCategory>(TCategory Category, TCategory? Parent)
    where TCategory : struct, Enum;
