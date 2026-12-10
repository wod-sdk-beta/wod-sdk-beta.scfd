namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

/// <summary>Declares the parent of an internal category.</summary>
/// <remarks>Goes on a member of a registry's internal category enum; a top category carries none.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class ParentCategoryAttribute : Attribute
{
    /// <summary>Initializes the parent of an internal category.</summary>
    /// <param name="parent">The parent's member of the registry's internal category enum.</param>
    public ParentCategoryAttribute(object parent)
    {
        Parent = parent;
    }

    /// <summary>Gets the parent's member, as written.</summary>
    public object Parent { get; }
}
