using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;

/// <summary>Maps a row of <c>scfd.tenants</c>.</summary>
internal sealed class TenantEntity
{
    public const string TableName = "tenants";

    public required Guid Id { get; set; }

    public required string Slug { get; set; }

    public required string Name { get; set; }

    public required TenantStatus Status { get; set; }

    public required bool IsPlatformCredentialsAllowed { get; set; }

    public required DateTimeOffset CreatedAt { get; set; }
}
