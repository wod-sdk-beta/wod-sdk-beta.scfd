using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiKeys;

/// <summary>Answers core's API key scheme from the module's key table and the configured operator key.</summary>
/// <remarks>A tenant key is live while unrevoked, unexpired and active; the operator key holds every scope.</remarks>
internal sealed class ModuleApiKeyRepository(
    IServiceProvider services,
    IOptions<ScfdModuleOptions> options,
    IUtcClock clock) : IApiKeyRepository
{
    // Built only for a tenant's key: the operator key is answered from the options.
    private ScfdDbContext Db => services.GetRequiredService<ScfdDbContext>();

    /// <inheritdoc />
    public async Task<ApiKeyRecord?> FindLiveByHashAsync(string hash, CancellationToken cancellationToken)
    {
        if (options.Value.OperatorApiKey is { Length: > 0 } operatorKey
            && string.Equals(ApiKeySecretFactory.ToHash(operatorKey), hash, StringComparison.Ordinal))
        {
            return new ApiKeyRecord
            {
                Id = ApiKeyConstants.OperatorKeyId,
                Name = ApiKeyConstants.OperatorKeyId,
                LastUsedAt = clock.UtcNow,
                Scopes = ScfdScopeConstants.All,
            };
        }

        var now = clock.UtcNow;
        var db = Db;
        var key = await (
                from row in db.ApiKeys.AsNoTracking()
                join tenant in db.Tenants.AsNoTracking() on row.TenantId equals tenant.Id
                where row.Hash == hash && row.RevokedAt == null && (row.ExpiresAt == null || row.ExpiresAt > now)
                      && tenant.Status == TenantStatus.Active
                select row)
            .SingleOrDefaultAsync(cancellationToken);

        return key is null
            ? null
            : new ApiKeyRecord { Id = key.Id.ToString(), Name = key.Name, LastUsedAt = key.LastUsedAt, Scopes = key.Scopes };
    }

    /// <inheritdoc />
    public async Task TouchAsync(
        string id,
        DateTimeOffset usedAt,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var keyId))
            return;

        await Db.ApiKeys.Where(row => row.Id == keyId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.LastUsedAt, usedAt.ToUniversalTime()), cancellationToken);
    }
}
