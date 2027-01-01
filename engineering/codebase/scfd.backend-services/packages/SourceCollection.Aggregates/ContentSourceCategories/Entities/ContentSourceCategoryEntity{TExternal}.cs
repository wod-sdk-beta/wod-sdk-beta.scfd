using System.Diagnostics.CodeAnalysis;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

/// <summary>Represents one external category of one content source, as the source's own enum member.</summary>
/// <typeparam name="TExternal">The source's external enum, such as <c>OlxExternalCategoryType</c>.</typeparam>
/// <remarks>The closed generic type is each source's entity; no class is written per source.</remarks>
internal sealed record ContentSourceCategoryEntity<TExternal> : ContentSourceCategoryEntity
    where TExternal : struct, Enum
{
    /// <summary>Creates a row for the store to fill.</summary>
    private ContentSourceCategoryEntity()
    {
    }

    /// <summary>Creates the row of a source's member, holding the route its enum declares.</summary>
    /// <param name="id">The row's identifier.</param>
    /// <param name="source">The member's source; the row takes its identifier and key, and leaves the navigation unset.</param>
    /// <param name="external">The source's external member.</param>
    /// <exception cref="ArgumentException">The member declares no route.</exception>
    [SetsRequiredMembers]
    public ContentSourceCategoryEntity(
        Guid id,
        ContentSourceEntity source,
        TExternal external)
    {
        Id = id;
        ContentSourceId = source.Id;
        ContentSourceKey = source.Key;
        External = external;
        Route = EnumRoutes<TExternal>.RouteOf(external)
            ?? throw new ArgumentException($"{typeof(TExternal).Name}.{external} declares no route.", nameof(external));
    }

    /// <summary>Creates the row as its member is declared now: with the member's route, or with none.</summary>
    /// <param name="id">The row's identifier.</param>
    /// <param name="source">The member's source; the row takes its identifier and key, and leaves the navigation unset.</param>
    /// <param name="external">The source's external member.</param>
    /// <returns>The row; one without a route clears the stored one when it is written.</returns>
    public static ContentSourceCategoryEntity<TExternal> AsDeclared(
        Guid id,
        ContentSourceEntity source,
        TExternal external)
    {
        return new()
        {
            Id = id,
            ContentSourceId = source.Id,
            ContentSourceKey = source.Key,
            External = external,
            Route = EnumRoutes<TExternal>.RouteOf(external),
        };
    }

    /// <summary>Gets the external member, which identifies the row within its source.</summary>
    public TExternal External { get; private init; }

    /// <inheritdoc />
    internal override string ExternalKey => EnumSnakeCaseNames<TExternal>.Names[External];
}
