using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace WoD.Sdk.Beta.Be.Platforms.ReadMethods;

/// <summary>Declares the ways a platform's content sources may be read, its default first.</summary>
/// <remarks>Read the declarations through <see cref="PlatformReadMethods"/>.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class PlatformReadMethodsAttribute : Attribute
{
    /// <summary>Initializes the read methods of a platform.</summary>
    /// <param name="readMethods">The ways the platform's content sources may be read, its default first.</param>
    public PlatformReadMethodsAttribute(params ContentSourceReadMethod[] readMethods)
    {
        ReadMethods = readMethods ?? [];
    }

    /// <summary>Gets the ways the platform's content sources may be read, as declared.</summary>
    public IReadOnlyList<ContentSourceReadMethod> ReadMethods { get; }
}
