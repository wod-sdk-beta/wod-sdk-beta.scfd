namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Attributes;

/// <summary>Declares the parent of an internal category.</summary>
/// <remarks>Goes on a member of a registry's internal category enum; a top category carries none.</remarks>
[AttributeUsage(AttributeTargets.Field)]
public sealed class ContentSourceCategoryParentAttribute : Attribute
{
    /// <summary>Initializes the parent of an internal category.</summary>
    /// <param name="parent">The parent's member of the registry's internal category enum.</param>
    public ContentSourceCategoryParentAttribute(object parent)
    {
        Parent = parent;
    }

    /// <summary>Gets the parent's member, as written.</summary>
    public object Parent { get; }
}
