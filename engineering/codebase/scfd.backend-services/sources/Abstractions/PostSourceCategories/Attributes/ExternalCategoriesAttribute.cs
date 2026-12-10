namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

/// <summary>Declares the external categories an internal leaf merges, each covering its whole route subtree.</summary>
/// <remarks>Goes on a member of a registry's internal category enum that has no children, never on a parent.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class ExternalCategoriesAttribute : Attribute
{
    /// <summary>Initializes the external categories of an internal leaf.</summary>
    /// <param name="categories">The members of the registry's external category enum the leaf merges.</param>
    public ExternalCategoriesAttribute(params object[] categories)
    {
        Categories = [.. categories];
    }

    /// <summary>Gets the external members, as written: in order, duplicates kept.</summary>
    public IReadOnlyList<object> Categories { get; }
}
