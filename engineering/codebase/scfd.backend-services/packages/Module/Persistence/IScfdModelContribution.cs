using Microsoft.EntityFrameworkCore;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Adds entity types to <see cref="ScfdDbContext"/>'s model for a host that composes them in.</summary>
/// <remarks>Register one with <c>AddScfdContentSourceCategories</c>.</remarks>
internal interface IScfdModelContribution
{
    /// <summary>Gets the key that names the contribution; no two contributions share one.</summary>
    string Key { get; }

    /// <summary>Gets the external enum the contribution maps; no two contributions share one.</summary>
    Type ExternalType { get; }

    /// <summary>Maps the contribution's entity types.</summary>
    /// <param name="modelBuilder">The context's model builder, with the shared mappings already applied.</param>
    void Apply(ModelBuilder modelBuilder);
}
