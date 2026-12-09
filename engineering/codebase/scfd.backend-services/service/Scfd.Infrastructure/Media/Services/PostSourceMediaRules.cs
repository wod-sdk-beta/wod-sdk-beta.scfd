using Scfd.Domain.Media.Models;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Infrastructure.Media.Services;

/// <summary>Resolves which image hosts each active web source's adapter declares, for the queue scan and the copy worker.</summary>
/// <remarks>The adapter is the one run planning picks (the last installed one that serves the source), read through the
/// registry broker, so no schema holds the declaration. The answer is kept for one queue scan interval, so a scan,
/// the claims after it and their copies share one registry read.</remarks>
internal sealed class PostSourceMediaRules(IServiceScopeFactory scopes, IEnumerable<ISourceAdapter> adapters, TimeProvider clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);
    private readonly SemaphoreSlim gate = new(1, 1);
    private IReadOnlyDictionary<Guid, PostSourceMediaRule> rules = new Dictionary<Guid, PostSourceMediaRule>();
    private DateTimeOffset expiresAt = DateTimeOffset.MinValue;

    /// <summary>Lists the sources whose adapter declares media hosts.</summary>
    public async Task<IReadOnlyCollection<PostSourceMediaRule>> ListAsync(CancellationToken ct) => (await LoadAsync(ct)).Values.ToArray();

    /// <summary>Finds a source's declared media hosts; null when its adapter declares none.</summary>
    public async Task<PostSourceMediaRule?> FindAsync(Guid postSourceId, CancellationToken ct) =>
        (await LoadAsync(ct)).GetValueOrDefault(postSourceId);

    private async Task<IReadOnlyDictionary<Guid, PostSourceMediaRule>> LoadAsync(CancellationToken ct)
    {
        if (clock.GetUtcNow() < expiresAt)
            return rules;

        await gate.WaitAsync(ct);

        try
        {
            if (clock.GetUtcNow() < expiresAt)
                return rules;

            rules = await ResolveAsync(ct);
            expiresAt = clock.GetUtcNow() + Lifetime;
            return rules;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<IReadOnlyDictionary<Guid, PostSourceMediaRule>> ResolveAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();

        if (await registry.ListPostSourcesAsync(ct) is not Result<IReadOnlyList<PostSourceModel>>.Success { Value: var sources })
            throw new InvalidOperationException("The source media rules could not list the sources.");

        var resolved = new Dictionary<Guid, PostSourceMediaRule>();
        foreach (var source in sources.Where(IsCopyable))
        {
            if (adapters.LastOrDefault(candidate => candidate.CanServe(source))?.Describe(source).Media is not { } media)
                continue;

            string[] domains = [.. media.Domains.Select(Domain).OfType<string>().Distinct()];
            if (domains.Length > 0)
                resolved[source.Id] = new(source.Id, domains, Math.Clamp(media.Limit, 0, PostSourceConstants.MaxPostImages), media.MinDelay);
        }

        return resolved;
    }

    /// <summary>Keeps a declared domain only when it is a dotted host name; the queue's pattern and the destination policy
    /// compare it in lower case.</summary>
    private static string? Domain(string value) => value.Trim().Trim('.').ToLowerInvariant() is { } domain
        && domain.Contains('.') && domain.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-') ? domain : null;

    /// <summary>The sources the queue's web branch covers: an active, permitted own-fetch source of a site-like family.</summary>
    private static bool IsCopyable(PostSourceModel source) => source.Status == PostSourceStatus.Active
        && source.Permission is PostSourcePermission.Open or PostSourcePermission.Granted
        && source.Posture == PostSourcePosture.OwnFetch
        && source.Family is PostSourceFamily.Site or PostSourceFamily.Page or PostSourceFamily.Structured
            or PostSourceFamily.Render or PostSourceFamily.Api or PostSourceFamily.Feed or PostSourceFamily.Listing;
}
