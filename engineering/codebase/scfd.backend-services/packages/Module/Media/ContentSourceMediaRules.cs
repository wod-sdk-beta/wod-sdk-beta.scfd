using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Resolves the image hosts each active web source's adapter declares.</summary>
/// <remarks>Described in <c>engineering/deployment/deployment.md</c> § Private source media.</remarks>
internal sealed class ContentSourceMediaRules(
    IServiceScopeFactory scopes,
    SourceReaders readers,
    IUtcClock clock)
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyDictionary<Guid, ContentSourceMediaRule> _rules = new Dictionary<Guid, ContentSourceMediaRule>();
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    /// <summary>Gets all sources whose adapter declares media hosts.</summary>
    public async Task<IReadOnlyCollection<ContentSourceMediaRule>> GetAllAsync(CancellationToken ct)
    {
        return (await LoadAsync(ct)).Values.ToArray();
    }

    /// <summary>Finds a source's declared media hosts; null when its adapter declares none.</summary>
    public async Task<ContentSourceMediaRule?> FindAsync(Guid contentSourceId, CancellationToken ct)
    {
        return (await LoadAsync(ct)).GetValueOrDefault(contentSourceId);
    }

    private async Task<IReadOnlyDictionary<Guid, ContentSourceMediaRule>> LoadAsync(CancellationToken ct)
    {
        if (clock.UtcNow < _expiresAt)
            return _rules;

        await _gate.WaitAsync(ct);

        try
        {
            if (clock.UtcNow < _expiresAt)
                return _rules;

            _rules = await ResolveAsync(ct);
            _expiresAt = clock.UtcNow + Lifetime;
            return _rules;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IReadOnlyDictionary<Guid, ContentSourceMediaRule>> ResolveAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();

        if (await registry.GetAllContentSourcesAsync(ct) is not Result<IReadOnlyList<ContentSourceModel>>.Success { Value: var sources })
            throw new InvalidOperationException("The source media rules could not list the sources.");

        var resolved = new Dictionary<Guid, ContentSourceMediaRule>();
        foreach (var source in sources.Where(IsCopyable))
        {
            if (readers.Of(source)?.Describe(source).Media is not { } media)
                continue;

            string[] domains = [.. media.Domains.Select(Domain).OfType<string>().Distinct()];
            if (domains.Length > 0)
                resolved[source.Id] = new(source.Id, domains, Math.Clamp(media.Limit, 0, PostMediaCopyConstants.MaxImagesPerPost), media.MinDelay);
        }

        return resolved;
    }

    /// <summary>Keeps a declared domain only when it is a dotted host name, in lower case.</summary>
    private static string? Domain(string value)
    {
        return value.Trim().Trim('.').ToLowerInvariant() is { } domain
            && domain.Contains('.') && domain.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '-') ? domain : null;
    }

    /// <summary>Tells whether a source is active and turned on.</summary>
    private static bool IsCopyable(ContentSourceModel source)
    {
        return source.Status == ContentSourceStatus.Active && source.IsTurnedOn;
    }
}
