using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Says which (subject type, domain) pairs are wanted extracted: the demand gate of Layer 2.</summary>
/// <remarks>The default reads <c>Scfd:Processing:Extraction:Wanted</c>; a selector replaces it.</remarks>
public interface IPostExtractionDemand
{
    /// <summary>Lists the pairs wanted now.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The wanted pairs; empty when nothing is wanted.</returns>
    ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default);
}

/// <summary>Represents one wanted pair: a subject type and a taxonomy key prefix.</summary>
/// <remarks>Example: <c>event</c> with <c>style-fashion</c>, or <c>listing</c> with <c>real-estate</c>.</remarks>
public sealed record PostExtractionWant
{
    /// <summary>Gets or sets the subject type: <c>event</c> or <c>listing</c>.</summary>
    public string SubjectType { get; set; } = "";

    /// <summary>Gets or sets the taxonomy key a post's domain must equal or sit under.</summary>
    public string Domain { get; set; } = "";

}

/// <summary>Matches a post's tags against the wanted pairs.</summary>
internal static partial class PostExtractionDemand
{
    /// <summary>Whether a pair is well formed: a known subject type and a taxonomy key.</summary>
    internal static bool IsValid(PostExtractionWant want) =>
        PostExtractionConstants.UseCaseFor(want.SubjectType?.Trim().ToLowerInvariant()) is not null
        && want.Domain is not null && TaxonomyKey().IsMatch(want.Domain.Trim().ToLowerInvariant());

    /// <summary>Normalizes the pairs: lowercase, trimmed, valid and distinct.</summary>
    internal static IReadOnlyList<PostExtractionWant> Normalize(IEnumerable<PostExtractionWant> wanted)
    {
        return [.. wanted.Where(IsValid)
            .Select(want => new PostExtractionWant
            {
                SubjectType = want.SubjectType.Trim().ToLowerInvariant(), Domain = want.Domain.Trim().ToLowerInvariant(),
            })
            .Distinct()];
    }

    /// <summary>Whether <paramref name="node"/> is <paramref name="key"/> or sits under it.</summary>
    internal static bool IsAtOrUnder(string node, string key) =>
        node == key || node.Length > key.Length && node.StartsWith(key, StringComparison.Ordinal) && node[key.Length] == '/';

    /// <summary>Returns the use case a post's tags qualify for, or null.</summary>
    /// <param name="wanted">The normalized wanted pairs.</param>
    /// <param name="subjectType">The post's subject type.</param>
    /// <param name="domains">The post's taxonomy nodes.</param>
    internal static string? Match(IReadOnlyList<PostExtractionWant> wanted, string? subjectType, IEnumerable<PostTagsDomain> domains) =>
        MatchPair(wanted, subjectType, domains) is not null ? PostExtractionConstants.UseCaseFor(subjectType) : null;

    /// <summary>Returns the first wanted pair a post's tags match, or null.</summary>
    /// <param name="wanted">The normalized wanted pairs.</param>
    /// <param name="subjectType">The post's subject type.</param>
    /// <param name="domains">The post's taxonomy nodes.</param>
    internal static PostExtractionWant? MatchPair(IReadOnlyList<PostExtractionWant> wanted, string? subjectType,
        IEnumerable<PostTagsDomain> domains)
    {
        if (PostExtractionConstants.UseCaseFor(subjectType) is null)
            return null;

        var nodes = domains.Select(domain => domain.Node).ToArray();
        return wanted.FirstOrDefault(want => want.SubjectType == subjectType
            && nodes.Any(node => IsAtOrUnder(node, want.Domain)));
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*$", RegexOptions.CultureInvariant)]
    private static partial Regex TaxonomyKey();
}

/// <summary>Reads demand from <see cref="PostExtractionOptions.Wanted"/> alone, each pair for every post.</summary>
internal sealed class ConfiguredPostExtractionDemand(IOptionsMonitor<PostExtractionOptions> options) : IPostExtractionDemand
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(PostExtractionDemand.Normalize(options.CurrentValue.Wanted));
}

/// <summary>Answers whether this host extracts at all: it composes the shared AI runner and a demand source.</summary>
internal sealed class PostExtractionGate(IServiceProvider services, IServiceProviderIsService registered)
{
    /// <summary>Gets whether extraction can queue and run in this host.</summary>
    internal bool IsEnabled => MissingDependencyType is null;

    /// <summary>Gets the type name of the service extraction lacks in this host; null when it can queue and run.</summary>
    internal string? MissingDependencyType => !registered.IsService(typeof(IAiRunner)) ? nameof(IAiRunner)
        : !registered.IsService(typeof(IPostExtractionDemand)) ? nameof(IPostExtractionDemand)
        : null;

    /// <summary>Gets whether a done extraction queues its post's subject resolution in this host.</summary>
    internal bool IsResolvingSubjects => services.GetService<SubjectGate>()?.IsEnabled == true;

    /// <summary>Lists the normalized wanted pairs; empty when the host does not extract.</summary>
    internal async ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken ct) =>
        IsEnabled && services.GetService<IPostExtractionDemand>() is { } demand
            ? PostExtractionDemand.Normalize(await demand.WantedAsync(ct))
            : [];

    /// <summary>Lists the pairs wanted at this moment: the module's demand reads them over the caller's connection.</summary>
    internal async ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(NpgsqlConnection connection, CancellationToken ct) =>
        IsEnabled && services.GetService<IPostExtractionDemand>() is { } demand
            ? PostExtractionDemand.Normalize(demand is SelectorPostExtractionDemand selectors
                ? await selectors.ReadWantedAsync(connection, null, ct)
                : await demand.WantedAsync(ct))
            : [];
}
