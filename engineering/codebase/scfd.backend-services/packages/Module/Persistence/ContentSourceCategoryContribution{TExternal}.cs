using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

/// <summary>Adds one source's category entity to the context's model.</summary>
/// <typeparam name="TExternal">The source's external enum.</typeparam>
/// <param name="source">The key of the source.</param>
internal sealed class ContentSourceCategoryContribution<TExternal>(ContentSourceKey source) : IScfdModelContribution
    where TExternal : struct, Enum
{
    /// <inheritdoc />
    public string Key => source.Value;

    /// <inheritdoc />
    public Type ExternalType => typeof(TExternal);

    /// <inheritdoc />
    public void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new ContentSourceCategoryEntityConfiguration<TExternal>(source));
    }
}
