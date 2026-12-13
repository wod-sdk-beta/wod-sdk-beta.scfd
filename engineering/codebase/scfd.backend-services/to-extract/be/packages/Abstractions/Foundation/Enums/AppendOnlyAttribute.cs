namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Marks an append-only enum: its members are only ever added or retired, never renamed or removed.</summary>
/// <remarks>Described in <c>to-extract/be/packages/Abstractions/README.md</c>.</remarks>
[AttributeUsage(AttributeTargets.Enum, AllowMultiple = false, Inherited = false)]
public sealed class AppendOnlyAttribute : Attribute
{
}
