namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Marks a member of an append-only enum that was dropped, with nothing in its place.</summary>
/// <remarks>Never delete or rename it; when another member replaces it, use <see cref="RetiredByAttribute"/>.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = false)]
public sealed class RetiredAttribute : Attribute
{
}
