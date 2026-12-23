using System.Text.RegularExpressions;
using Npgsql;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    private const int MinimumDuplicateText = 64;
    private const int CandidateLimit = 16;
    private const int MaximumSimilarText = 24_000;
    private const float SimilarityFloor = .89f;

    /// <summary>The most text searches one changed reading runs; a copy past them stands alone.</summary>
    private const int TextSearchLimit = 16;

    private static readonly Regex DuplicateNumbers = new(@"\p{Nd}+", RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(100));

    /// <summary>Rechecks a changed reading and the copies that depended on it, inside the container lock.</summary>
    private static async Task RefreshDuplicatesAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid linkId, DateTimeOffset now, CancellationToken ct)
    {
        var recheck = new List<Guid> { linkId };
        foreach (var copy in await PostgresPostDuplicateRepository.DeleteForLinkAsync(connection, transaction, linkId, ct))
            if (copy != linkId)
                recheck.Add(copy);

        var references = new HashSet<Guid>();
        int searches = 0;
        foreach (var member in recheck)
        {
            if (references.Contains(member))
                continue;

            var match = await FindContentMatchAsync(connection, transaction, member, references, isTextSearched: false, ct);
            if (match is null && searches++ < TextSearchLimit)
                match = await FindContentMatchAsync(connection, transaction, member, references, isTextSearched: true, ct);
            references.Add(match?.LinkId ?? member);
            if (match is { } confirmed)
                await PostgresPostDuplicateRepository.InsertAsync(connection, transaction, member, confirmed.LinkId,
                    confirmed.Score == 1f ? PostDuplicateMatchType.Exact : PostDuplicateMatchType.Similar, confirmed.Score, now, ct);
        }
    }

    /// <summary>Finds the link's best match by projection hash, among given links and, when asked, by text.</summary>
    private static async Task<(Guid LinkId, float Score)?> FindContentMatchAsync(NpgsqlConnection connection, NpgsqlTransaction transaction,
        Guid linkId, IReadOnlyCollection<Guid> givenLinkIds, bool isTextSearched, CancellationToken ct)
    {
        if (await PostgresPostDuplicateRepository.ReadReadingAsync(connection, transaction, linkId, ct) is not { } raw)
            return null;

        var incoming = StoreJson.Read(raw, PostgresPostRepository.EmptyEnvelope());
        string normalized = NormalizeText(incoming);

        if (normalized.Length < MinimumDuplicateText && incoming.Media.Count == 0)
            return null;

        // Match text is a bounded index probe. The decision below compares the source readings in full.
        int chars = Math.Min(1000, normalized.Length);
        if (chars < normalized.Length && char.IsHighSurrogate(normalized[chars - 1]))
            chars--;
        string prefix = normalized[..chars];
        var candidates = await PostgresPostDuplicateRepository.ReadCandidatesAsync(connection, transaction, linkId, [.. givenLinkIds], prefix,
            isTextSearched && prefix.Length >= MinimumDuplicateText, SimilarityFloor, CandidateLimit, ct);

        (Guid LinkId, float Score)? best = null;
        foreach (var candidate in candidates)
        {
            float score = ContentSimilarity(incoming, normalized, candidate.Envelope, candidate.IsExactProjection);
            if (score >= SimilarityFloor && (best is null || score > best.Value.Score))
                best = (candidate.LinkId, score);

            if (score == 1)
                break;
        }

        return best;
    }

    private static float ContentSimilarity(PostEnvelope incoming, string normalized, PostEnvelope candidate, bool isExactProjection)
    {
        if (!NumberSignature(incoming).AsSpan().SequenceEqual(NumberSignature(candidate))
            || !string.Equals(StoreJson.Write(incoming.Contacts), StoreJson.Write(candidate.Contacts), StringComparison.Ordinal)
            || incoming.Media.Count != candidate.Media.Count
            || !incoming.Media.Zip(candidate.Media, IsSameMedia).All(same => same))
            return 0;
        if (isExactProjection)
            return 1;

        string reference = NormalizeText(candidate);

        if (normalized.Length < MinimumDuplicateText || reference.Length < MinimumDuplicateText)
            return 0;
        if (normalized == reference)
            return 1;
        if (normalized.Length > MaximumSimilarText || reference.Length > MaximumSimilarText
            || !DuplicateNumbers.Matches(normalized).Select(match => match.Value)
                .SequenceEqual(DuplicateNumbers.Matches(reference).Select(match => match.Value), StringComparer.Ordinal))
            return 0;

        var currentShingles = Shingles(normalized);
        var referenceShingles = Shingles(reference);
        int shared = currentShingles.Count(referenceShingles.Contains);
        int total = currentShingles.Count + referenceShingles.Count - shared;
        return total == 0 ? 0 : Math.Min(.999f, (float)shared / total);
    }

    private static bool IsSameMedia(PostMedia first, PostMedia second)
    {
        if (first.Type != second.Type)
            return false;
        if (!string.IsNullOrWhiteSpace(first.Hash) && !string.IsNullOrWhiteSpace(second.Hash))
            return string.Equals(first.Hash, second.Hash, StringComparison.OrdinalIgnoreCase);

        return string.Equals(MediaAddress(first.Url), MediaAddress(second.Url), StringComparison.Ordinal);
    }

    private static string MediaAddress(string value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            return value;
        if (uri.IdnHost.EndsWith(InstagramConstants.CdnHostSuffix, StringComparison.Ordinal)
            || uri.IdnHost.EndsWith(InstagramConstants.FacebookCdnHostSuffix, StringComparison.Ordinal))
            return uri.AbsolutePath;

        return NormalizeUrl(value);
    }

    private static HashSet<string> Shingles(string text)
    {
        var tokens = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var shingles = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i <= tokens.Length - 4; i++)
            shingles.Add(string.Join(' ', tokens.AsSpan(i, 4)));

        return shingles;
    }
}
