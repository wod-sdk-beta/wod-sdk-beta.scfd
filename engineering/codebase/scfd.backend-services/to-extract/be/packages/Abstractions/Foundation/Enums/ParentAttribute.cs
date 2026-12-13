namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Declares the parent of an enum member, which makes the enum's members a tree.</summary>
/// <remarks>Read the tree through <see cref="EnumTree{TEnum}"/>.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class ParentAttribute : Attribute
{
    /// <summary>Initializes the parent of a member.</summary>
    /// <param name="parent">The member of the same enum the member falls under.</param>
    public ParentAttribute(object parent)
    {
        Parent = parent;
    }

    /// <summary>Gets the parent's member, as written.</summary>
    public object Parent { get; }
}
