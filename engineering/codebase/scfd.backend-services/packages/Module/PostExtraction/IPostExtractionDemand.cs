using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Says which (subject type, domain) pairs some subscriber wants extracted, and in which container: the demand
/// gate of Layer 2.</summary>
/// <remarks>The module's default reads <c>Scfd:Processing:Extraction:Wanted</c>; the subscription selector replaces
/// it by registering its own implementation before <c>AddScfdPostExtraction</c>. A post qualifies for a pair when its
/// done <c>post-tags</c> answer has the pair's subject type and a domain node at or under the pair's key, and the pair
/// names no container or the post's own.</remarks>
public interface IPostExtractionDemand
{
    /// <summary>Lists the pairs wanted now.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The wanted pairs; empty when nothing is wanted.</returns>
    ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default);
}

/// <summary>Represents one wanted pair: a subject type and a taxonomy key prefix, in one container or in every one.</summary>
/// <remarks>Example: <c>event</c> with <c>style-fashion</c> for a fashion events feed, <c>listing</c> with <c>real-estate</c> for a
/// housing app.</remarks>
public sealed record PostExtractionWant
{
    /// <summary>Gets or sets the subject type: <c>event</c> or <c>listing</c>.</summary>
    public string SubjectType { get; set; } = "";

    /// <summary>Gets or sets the taxonomy key the post's domain must equal or sit under, such as <c>style-fashion</c>.</summary>
    public string Domain { get; set; } = "";

    /// <summary>Gets the container whose posts the pair applies to: the one a selector subscription follows. Null applies
    /// it in every container; the configured list (<c>Scfd:Processing:Extraction:Wanted</c>) is always read that way.</summary>
    public Guid? ContainerId { get; init; }
}

/// <summary>Matches a post's tags against the wanted pairs.</summary>
internal static partial class PostExtractionDemand
{
    /// <summary>Whether a pair is well formed: a known subject type and a taxonomy key.</summary>
    internal static bool IsValid(PostExtractionWant want) =>
        PostExtractionConstants.UseCaseFor(want.SubjectType?.Trim().ToLowerInvariant()) is not null
        && want.Domain is not null && TaxonomyKey().IsMatch(want.Domain.Trim().ToLowerInvariant());

    /// <summary>Reads configured pairs as applying in every container: the configured list names no container.</summary>
    internal static IEnumerable<PostExtractionWant> Everywhere(IEnumerable<PostExtractionWant> configured) =>
        configured.Select(want => want.ContainerId is null ? want : want with { ContainerId = null });

    /// <summary>Normalizes the pairs: lowercase, trimmed, valid and distinct; a pair wanted in one container is dropped
    /// when the same pair is wanted in every container.</summary>
    internal static IReadOnlyList<PostExtractionWant> Normalize(IEnumerable<PostExtractionWant> wanted)
    {
        var normalized = wanted.Where(IsValid)
            .Select(want => new PostExtractionWant
            {
                SubjectType = want.SubjectType.Trim().ToLowerInvariant(), Domain = want.Domain.Trim().ToLowerInvariant(), ContainerId = want.ContainerId,
            })
            .Distinct()
            .ToArray();
        var everywhere = normalized.Where(want => want.ContainerId is null).Select(want => (want.SubjectType, want.Domain)).ToHashSet();

        return [.. normalized.Where(want => want.ContainerId is null || !everywhere.Contains((want.SubjectType, want.Domain)))];
    }

    /// <summary>Whether a pair applies to a container's posts: it names no container, or that one.</summary>
    internal static bool AppliesTo(PostExtractionWant want, Guid containerId) => want.ContainerId is not { } own || own == containerId;

    /// <summary>Whether <paramref name="node"/> is <paramref name="key"/> or sits under it: <c>style-fashion/womens-fashion</c>
    /// is under <c>style-fashion</c>; <c>style-fashion-x</c> is not.</summary>
    internal static bool AtOrUnder(string node, string key) =>
        node == key || node.Length > key.Length && node.StartsWith(key, StringComparison.Ordinal) && node[key.Length] == '/';

    /// <summary>Returns the use case a post's tags qualify for, or null: its subject type must be wanted, in its container
    /// or in every one, with a domain that one of its nodes equals or sits under.</summary>
    /// <param name="wanted">The normalized wanted pairs.</param>
    /// <param name="containerId">The post's container.</param>
    /// <param name="subjectType">The post's subject type.</param>
    /// <param name="domains">The post's taxonomy nodes.</param>
    internal static string? Match(IReadOnlyList<PostExtractionWant> wanted, Guid containerId, string? subjectType, IEnumerable<PostTagsDomain> domains) =>
        MatchPair(wanted, containerId, subjectType, domains) is not null ? PostExtractionConstants.UseCaseFor(subjectType) : null;

    /// <summary>Returns the first wanted pair a post's tags match, or null: a pair that applies to its container, its
    /// subject type, and a domain one of its nodes equals or sits under.</summary>
    /// <param name="wanted">The normalized wanted pairs.</param>
    /// <param name="containerId">The post's container.</param>
    /// <param name="subjectType">The post's subject type.</param>
    /// <param name="domains">The post's taxonomy nodes.</param>
    internal static PostExtractionWant? MatchPair(IReadOnlyList<PostExtractionWant> wanted, Guid containerId, string? subjectType,
        IEnumerable<PostTagsDomain> domains)
    {
        if (PostExtractionConstants.UseCaseFor(subjectType) is null)
            return null;

        var nodes = domains.Select(domain => domain.Node).ToArray();
        return wanted.FirstOrDefault(want => AppliesTo(want, containerId) && want.SubjectType == subjectType
            && nodes.Any(node => AtOrUnder(node, want.Domain)));
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*(/[a-z0-9]+(-[a-z0-9]+)*)*$", RegexOptions.CultureInvariant)]
    private static partial Regex TaxonomyKey();
}

/// <summary>Reads demand from <see cref="PostExtractionOptions.Wanted"/> alone, each pair in every container; a host that
/// composes the subscription selectors replaces it with one that adds each active selector's pairs for its own container
/// and keeps this list for pairs no selector names.</summary>
internal sealed class ConfiguredPostExtractionDemand(IOptionsMonitor<PostExtractionOptions> options) : IPostExtractionDemand
{
    public ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(PostExtractionDemand.Normalize(PostExtractionDemand.Everywhere(options.CurrentValue.Wanted)));
}

/// <summary>Answers whether this host extracts at all: it composes the shared AI runner and a demand source.</summary>
internal sealed class PostExtractionGate(IServiceProvider services, IServiceProviderIsService registered)
{
    /// <summary>Gets whether extraction can queue and run in this host.</summary>
    internal bool Enabled => registered.IsService(typeof(IAiRunner)) && registered.IsService(typeof(IPostExtractionDemand));

    /// <summary>Lists the normalized wanted pairs; empty when the host does not extract.</summary>
    internal async ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken ct) =>
        Enabled && services.GetService<IPostExtractionDemand>() is { } demand
            ? PostExtractionDemand.Normalize(await demand.WantedAsync(ct))
            : [];
}
