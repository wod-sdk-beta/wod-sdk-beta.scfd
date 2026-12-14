using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Registers the adapter's sections as dormant pipelines on creation and backfills existing sources.</summary>
internal sealed class ContentSourceSectionRegistration(ScfdDbContext db, IEnumerable<ISourceAdapter> adapters, TimeProvider clock)
{
    internal async Task ReconcileAsync(CancellationToken ct)
    {
        if (!adapters.Any(adapter => adapter is IContentSourceSectionCatalog))
            return;

        // A source the instance turned off is skipped: staging adds dormant pipelines to it, and nothing of it changes while it is off.
        var off = await db.CatalogRecords.AsNoTracking().Where(record => !record.IsTurnedOn).Select(record => record.Key).ToListAsync(ct);
        var sources = await db.ContentSourceSettings.AsNoTracking().Where(row => row.Status == ContentSourceStatus.Active
            && (row.CatalogKey == null || !off.Contains(row.CatalogKey))).ToListAsync(ct);
        foreach (ContentSourceSettingsEntity row in sources)
        {
            if (PassiveSections(row.ToModel()).Count == 0)
                continue;

            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            ContentSourceSettingsEntity? current = await RelationalQueryableExtensions.FromSql(db.ContentSourceSettings,
                $"SELECT * FROM scfd.content_source_settings WHERE content_source_id = {row.ContentSourceId} FOR UPDATE").AsNoTracking().SingleOrDefaultAsync(ct);
            if (current is { Status: ContentSourceStatus.Active })
                await StageAsync(current.ToModel(), ct);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            db.ChangeTracker.Clear();
        }
    }

    internal async Task StageAsync(ContentSourceModel source, CancellationToken ct)
    {
        var sections = PassiveSections(source);

        if (sections.Count == 0)
            return;

        var descriptor = adapters.LastOrDefault(adapter => adapter.CanServe(source))?.Describe(source);
        var address = ContentSourceAddress.Resolve(source, descriptor)
            ?? throw new InvalidOperationException("The adapter's content source address is invalid.");
        var scopes = await db.Pipelines.AsNoTracking().Where(row => row.ContentSourceId == source.Id)
            .Select(row => row.Scope).ToListAsync(ct);
        var urls = scopes.Select(json => StoreJson.Read(json, new PipelineScope()).Url)
            .Where(url => url is not null).Select(url => url!.TrimEnd('/')).ToHashSet(StringComparer.Ordinal);
        DateTimeOffset now = clock.GetUtcNow();
        foreach (ContentSourceSectionDefinition section in sections)
        {
            if (!Uri.TryCreate(section.Url, UriKind.Absolute, out Uri? url) || url.Scheme != Uri.UriSchemeHttps
                || !url.IsDefaultPort || url.UserInfo.Length != 0
                || !address.HasOrigin(url))
                throw new InvalidOperationException("The adapter's section must be on the registered content source host.");
            if (!urls.Add(section.Url.TrimEnd('/')))
                continue;

            var scope = new PipelineScope { Url = section.Url, IsRestrictedToPath = section.IsRestrictedToPath };
            var (key, error) = RegistrationRules.CanonicalScopeKey(scope);

            if (error is not null)
                throw new InvalidOperationException(error.Message);

            db.Pipelines.Add(new PipelineEntity
            {
                Id = Guid.CreateVersion7(now), ContentSourceId = source.Id,
                Name = $"{section.Label} ({section.Locale})", ScopeKey = key!, Scope = StoreJson.Write(scope),
                Status = PipelineStatus.Active, StateSince = now, IsPinned = false, AiModeType = AiModeType.Off,
                Limits = StoreJson.Write(new PipelineLimits
                {
                    MaxPages = 5, MaxItems = 150, MaxRequests = 180, MaxBytes = 30_000_000,
                    MaxDuration = TimeSpan.FromMinutes(10), MaxProbes = 100,
                }),
                StepOverrides = "{}", CreatedAt = now,
            });
        }
    }

    private IReadOnlyList<ContentSourceSectionDefinition> PassiveSections(ContentSourceModel source) =>
        adapters.LastOrDefault(adapter => adapter.CanServe(source)) is IContentSourceSectionCatalog catalog
            ? catalog.Sections(source).Where(section => section.ShouldRegisterPassivePipeline).ToArray() : [];
}

/// <summary>Reconciles registered source sections after the SCFD schema is ready.</summary>
public static class ContentSourceSectionStartupExtensions
{
    /// <summary>Creates missing passive sections without changing existing pipelines or subscriptions.</summary>
    public static async Task ReconcileScfdContentSourceSectionsAsync(this IServiceProvider services, CancellationToken ct)
    {
        await using AsyncServiceScope scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ContentSourceSectionRegistration>().ReconcileAsync(ct);
    }
}
