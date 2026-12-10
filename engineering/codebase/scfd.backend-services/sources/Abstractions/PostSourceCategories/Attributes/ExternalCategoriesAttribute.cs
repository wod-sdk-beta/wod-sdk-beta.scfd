namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

/// <summary>Declares the external categories an internal leaf merges, each covering its whole route subtree.</summary>
/// <remarks>
/// - Goes on a member of a registry's internal category enum that has no children, such as <c>OlxInternalCategoryType</c>; a
///   parent carries none, since it gets its descendants', and a member of an external enum must not carry it.
/// - The arguments are typed <see cref="object"/> to keep a call site short,
///   <c>[ExternalCategories(OlxExternalCategoryType.Jobs)]</c>;
///   <see cref="PostSourceCategories{TExternal, TInternal}"/> checks at construction that each is a defined member of the
///   registry's external enum.
/// </remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class ExternalCategoriesAttribute : Attribute
{
    /// <summary>Initializes the external categories of an internal leaf.</summary>
    /// <param name="categories">The members of the registry's external category enum the leaf merges, in the order
    /// written.</param>
    public ExternalCategoriesAttribute(params object[] categories)
    {
        Categories = [.. categories];
    }

    /// <summary>Gets the external members, as written: in order, duplicates kept.</summary>
    public IReadOnlyList<object> Categories { get; }
}
