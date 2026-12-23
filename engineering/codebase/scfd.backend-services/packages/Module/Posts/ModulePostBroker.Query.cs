using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    /// <inheritdoc />
    public async Task<Result<PostModel>> GetPostAsync(Guid postId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var post = await PostgresPostRepository.ReadPostAsync(listingMaps, connection, null, postId, cancellationToken);

        return post is null ? Missing<PostModel>("Post not found in the container.") : Result<PostModel>.Ok(post);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<PostModel>>> ListPostsAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 500)
            return Invalid<IReadOnlyList<PostModel>>("The limit must be between 1 and 500.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        var ids = await PostgresPostRepository.ReadRecentIdsAsync(connection, limit, cancellationToken);

        if (ids.Count == 0)
            return Result<IReadOnlyList<PostModel>>.Ok([]);

        return Result<IReadOnlyList<PostModel>>.Ok(await PostgresPostRepository.ReadPostsAsync(listingMaps, connection, null, ids, cancellationToken));
    }

    private static async Task<Guid?> FindDuplicateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Capture capture, PostEnvelope envelope, byte[] contentHash, CancellationToken ct)
    {
        if (capture.RoleType is LinkRoleType.Part or LinkRoleType.Reply) return null;

        var normalized = NormalizeText(envelope);
        var candidates = await PostgresPostRepository.ReadDuplicateCandidatesAsync(connection, transaction, UrlKey(capture),
            string.IsNullOrWhiteSpace(capture.OriginKey) ? null : capture.OriginKey, Kind(envelope), capture.ContentProjection.Length >= 64, contentHash,
            normalized.Length >= 64, MD5.HashData(Encoding.UTF8.GetBytes(normalized)), NumberSignature(envelope), StoreJson.Write(envelope.Contacts), ct);

        return candidates.Count == 1 ? candidates[0] : null;
    }

    /// <summary>Resolves a post from its links' readings and records its revision.</summary>
    /// <remarks>With <paramref name="onlyIfChanged"/> an unchanged <c>base</c> writes nothing.</remarks>
    private async Task<bool> ResolveAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, DateTimeOffset now, bool increment, CancellationToken ct,
        bool onlyIfChanged = false)
    {
        var readings = await PostgresPostRepository.ReadReadingsAsync(connection, transaction, postId, ct);

        if (readings.Count == 0) return false;

        var previous = increment ? await PostRevisionLog.ReadAsync(connection, transaction, postId, ct) : null;
        var (resolved, provenance) = ResolveFields(readings);
        var contentHash = PostTagsContent.Hash(resolved);
        var signature = NumberSignature(resolved);
        var stored = await PostgresPostTagsRepository.ReadStoredAnswersAsync(connection, transaction, postId, contentHash, ct);
        if (await WriteImpliedTagsAsync(connection, transaction, postId, resolved, provenance, contentHash,
                increment && !onlyIfChanged ? 1 : 0, now, ct) is { } impliedTags)
            stored = (impliedTags, null);
        resolved = PostTagsOverlay.Apply(resolved, stored.Tags);
        resolved = PostExtractionOverlay.Apply(resolved, stored.Event);

        if (onlyIfChanged && await PostgresPostRepository.IsBaseUnchangedAsync(connection, transaction, postId, resolved, ct))
            return false;

        string normalizedText = NormalizeText(resolved);
        int matchLength = Math.Min(1000, normalizedText.Length);
        if (matchLength < normalizedText.Length && char.IsHighSurrogate(normalizedText[matchLength - 1]))
            matchLength--;
        await PostgresPostRepository.RollUpStateAsync(connection, transaction, postId, now, ct);
        await PostgresPostRepository.WriteResolvedAsync(connection, transaction, postId, resolved, provenance, Kind(resolved), increment ? 1 : 0, now,
            normalizedText[..matchLength], MD5.HashData(Encoding.UTF8.GetBytes(normalizedText)), signature, readings[0].LinkId, ct);
        await PostRevisionLog.RecordAsync(connection, transaction, postId, previous, now, ct);
        await QueueTagsAsync(connection, transaction, postId, resolved, contentHash, now, ct);
        await QueueFollowUpAsync(connection, transaction, postId, contentHash, now, ct);

        return true;
    }

    /// <summary>Holds the field sources that qualify another field: <c>organizer</c> qualifies <c>author</c>.</summary>
    private static readonly IReadOnlyDictionary<string, string> QualifiedFields = new Dictionary<string, string>
    {
        ["organizer"] = "author",
        ["listing"] = "extras",
    };

    private static (PostEnvelope Envelope, IReadOnlyDictionary<string, Guid> Provenance) ResolveFields(IReadOnlyList<(Guid LinkId, PostEnvelope Envelope)> readings)
    {
        var values = new Dictionary<string, JsonElement>();
        var provenance = new Dictionary<string, Guid>();
        var extractionSources = new Dictionary<string, FieldSource>();
        foreach (var (linkId, envelope) in readings)
        {
            var json = JsonSerializer.SerializeToElement(envelope, WoD.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default);
            foreach (var field in json.EnumerateObject())
            {
                if (field.Name == "fieldSources" || values.ContainsKey(field.Name) || !HasValue(field.Value)) continue;

                values.Add(field.Name, field.Value.Clone());
                if (field.Name is not "schema" and not "extraction" and not "fieldSources") provenance.Add(field.Name, linkId);
                if (envelope.FieldSources.TryGetValue(field.Name, out var extractionSource)) extractionSources[field.Name] = extractionSource;
                foreach (var (qualifier, qualified) in QualifiedFields)
                    if (field.Name == qualified && envelope.FieldSources.TryGetValue(qualifier, out var qualifierContentSource))
                        extractionSources[qualifier] = qualifierContentSource;
            }
        }
        values["fieldSources"] = JsonSerializer.SerializeToElement(extractionSources, WoD.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default);
        return (StoreJson.Read(StoreJson.Write(values), readings[0].Envelope), provenance);
    }

    private static bool HasValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null or JsonValueKind.Undefined => false,
        JsonValueKind.Array => value.GetArrayLength() > 0,
        JsonValueKind.Object => value.EnumerateObject().Any(),
        JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
        _ => true,
    };

    /// <summary>Returns the text a post is matched by: composed, lower case, one space between words.</summary>
    internal static string NormalizeText(PostEnvelope value) => Regex.Replace(
        $"{value.Title}\n{value.Text}".Normalize(NormalizationForm.FormC).ToLowerInvariant(), @"\s+", " ").Trim();

    /// <summary>Hashes an envelope's dates and prices for duplicate matching.</summary>
    /// <remarks>The hashed key names never change, so every stored <c>num_sig</c> still matches.</remarks>
    internal static byte[] NumberSignature(PostEnvelope value) => MD5.HashData(Encoding.UTF8.GetBytes(StoreJson.Write(new
        {
            value.Dates, value.Prices,
        })
        .Replace("\"isYearInferred\":", "\"yearInferred\":", StringComparison.Ordinal)
        .Replace("\"isNegotiable\":", "\"negotiable\":", StringComparison.Ordinal)));

}
