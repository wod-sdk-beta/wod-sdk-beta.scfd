namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;

/// <summary>Declares the parent of an internal category.</summary>
/// <remarks>
/// - Goes on a member of a registry's internal category enum, such as <c>OlxInternalCategoryType</c>; a top category carries
///   none, and a member of an external enum must not carry it.
/// - The argument is typed <see cref="object"/> to keep a call site short,
///   <c>[ParentCategory(OlxInternalCategoryType.RealEstate)]</c>; <see cref="PostSourceCategories{TExternal, TInternal}"/>
///   checks at construction that it is a defined member of the registry's internal enum.
/// </remarks>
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
