namespace WoD.Sdk.Beta.Be.Foundation.Naming;

/// <summary>Declares the English display name of an enum member, as a person reads it.</summary>
/// <remarks>Read the names through <see cref="EnumDisplayNames{TEnum}"/>.</remarks>
/// <param name="name">The English display name, for example <c>Mobile phones</c>.</param>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
public sealed class EnumDisplayNameAttribute(string name) : Attribute
{
    /// <summary>Gets the English display name.</summary>
    public string Name { get; } = name;
}
