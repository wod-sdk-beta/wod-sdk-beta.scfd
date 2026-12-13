namespace WoD.Sdk.Beta.Be.Foundation.Enums;

/// <summary>Marks a retired member of an append-only enum, and names the member that replaces it.</summary>
/// <remarks>Never delete or rename the member; carry it instead of <see cref="RetiredAttribute"/>.</remarks>
[AttributeUsage(AttributeTargets.Field, AllowMultiple = true)]
public sealed class RetiredByAttribute : Attribute
{
    /// <summary>Initializes the successor of a retired member.</summary>
    /// <param name="successor">The member of the same enum that replaces the retired one.</param>
    public RetiredByAttribute(object successor)
    {
        Successor = successor;
    }

    /// <summary>Gets the successor's member, as written.</summary>
    public object Successor { get; }
}
