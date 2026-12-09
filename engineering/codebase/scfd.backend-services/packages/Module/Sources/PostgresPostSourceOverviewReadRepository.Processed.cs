using System.Data;
using System.Globalization;
using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using static WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.ProcessedAnswerText;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Holds the read of the processed posts, which map the stored rows into the processed models; the SQL is in the main part.</summary>
internal static partial class PostgresPostSourceOverviewReadRepository
{
    /// <summary>Reads a processed page in two phases over one snapshot: <see cref="ProcessedScanSql"/> gives the general
    /// filter set every processed post's filter, sort and facet fields, then <see cref="ProcessedSql"/> reads the page's
    /// posts in full, in the page's order.</summary>
    /// <param name="dataSource">The store.</param>
    /// <param name="postSourceId">The source whose processed posts are read.</param>
    /// <param name="selection">The query's selection, which takes each post's facts and answers with the page.</param>
    /// <param name="search">The search text, or empty.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>The page and its posts in full, in the page's order.</returns>
    internal static async Task<(PostSourceProcessedPage Page, List<ProcessedPostModel> Shown)> ReadProcessedPageAsync(NpgsqlDataSource dataSource,
        Guid postSourceId, PostSourceProcessedQuerySelection selection, string search, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        await WithoutJitAsync(connection, transaction, ct);
        await using (var scan = ProcessedScan(connection, transaction, postSourceId, search))
        await using (var reader = await scan.ExecuteReaderAsync(ct))
            while (await reader.ReadAsync(ct))
                selection.Add(ReadProcessedFacts(reader), reader.GetBoolean(12));

        var page = selection.Complete();

        if (page.Items.Count == 0)
            return (page, []);

        var byId = (await ReadProcessedPostsAsync(connection, transaction, postSourceId, [.. page.Items.Select(post => post.PostId)], ct))
            .ToDictionary(row => row.Post.PostId);
        return (page, [.. page.Items.Select(post => byId[post.PostId])]);
    }

    /// <summary>Runs <see cref="ProcessedSql"/> for the named posts of a source; a post the source does not hold, or one not
    /// processed, has no row.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The transaction the read joins, or null.</param>
    /// <param name="postSourceId">The source.</param>
    /// <param name="ids">The posts.</param>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>Each found post in full, its answers still unpriced.</returns>
    internal static async Task<List<ProcessedPostModel>> ReadProcessedPostsAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        Guid postSourceId, Guid[] ids, CancellationToken ct)
    {
        await using var command = ProcessedRows(connection, transaction, postSourceId, ids);
        var rows = new List<ProcessedPostModel>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            rows.Add(ReadProcessed(reader));

        return rows;
    }

    /// <summary>Reads one row of <see cref="PostgresPostSourceOverviewReadRepository.ProcessedScanSql"/> as the general filter set sees a processed post: no answer
    /// beyond the tags' subject type, no image.</summary>
    private static PostSourceProcessedPostModel ReadProcessedFacts(NpgsqlDataReader reader) => new()
    {
        PostId = reader.GetGuid(0),
        Revision = reader.GetInt32(1),
        FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(2),
        Title = reader.GetString(3),
        Url = reader.GetString(4),
        Type = StoredKind(reader.GetString(5)),
        Status = Enum.Parse<PostStatus>(reader.GetString(6), true),
        PostedAt = reader.IsDBNull(7) ? null : reader.GetString(7),
        Language = reader.IsDBNull(8) ? null : reader.GetString(8),
        PipelineId = reader.IsDBNull(9) ? null : reader.GetGuid(9),
        GoneAt = reader.IsDBNull(10) ? null : reader.GetFieldValue<DateTimeOffset>(10),
        Tags = new ProcessedTagsModel
        {
            Status = ExtractionStatus.Done,
            SubjectType = StoredOrNone<PostSubjectType>(reader.IsDBNull(11) ? null : reader.GetString(11)),
            Answer = new ProcessedAnswerModel { AnsweredAt = DateTimeOffset.MinValue },
        },
    };

    private static ProcessedPostModel ReadProcessed(NpgsqlDataReader reader)
    {
        string? Text(int index) => reader.IsDBNull(index) ? null : reader.GetString(index);
        int? Number(int index) => reader.IsDBNull(index) ? null : reader.GetInt32(index);
        Guid? Id(int index) => reader.IsDBNull(index) ? null : reader.GetGuid(index);

        var rule = Text(39) is { } hash && hash.StartsWith(PostTagsConstants.RuleHashPrefix, StringComparison.Ordinal)
            ? hash[PostTagsConstants.RuleHashPrefix.Length..] : null;
        var tags = new ProcessedTagsModel
        {
            Status = Stored<ExtractionStatus>(reader.GetString(5)),
            ErrorType = StoredOrNone<AiFailureReasonType>(Text(6)),
            IsCurrent = reader.GetBoolean(7),
            SubjectType = StoredOrNone<PostSubjectType>(Text(8)),
            Domains = JsonSerializer.Deserialize<ProcessedDomainModel[]>(reader.GetString(9), JsonOptionsConstants.Default) ?? [],
            Topics = reader.GetFieldValue<string[]>(10),
            About = Text(11),
            TimeframeType = StoredOrNone<PostTimeframeType>(Text(12)),
            TitleEn = Text(13),
            Confidence = reader.IsDBNull(14) ? null : reader.GetDecimal(14),
            Flags = Flags(reader.GetString(15)),
            Answer = Answer(Text(16), Number(17), reader.GetFieldValue<DateTimeOffset>(19)) with { Rule = rule },
        };
        ProcessedExtractionModel? extraction = null;
        if (Text(21) is { } useCase)
        {
            var answer = Text(25);
            extraction = new ProcessedExtractionModel
            {
                UseCaseType = Stored<ExtractionUseCaseType>(useCase),
                Status = Stored<ExtractionStatus>(reader.GetString(22)),
                ErrorType = StoredOrNone<AiFailureReasonType>(Text(23)),
                RoleType = StoredOrNone<SubjectRoleType>(Text(24)),
                Event = answer is not null && useCase == "extract-event" ? EventSummary(answer) : null,
                Listing = answer is not null && useCase == "extract-listing" ? ListingSummary(answer) : null,
                Flags = Flags(reader.GetString(26)),
                Answer = Answer(Text(27), Number(28), reader.GetFieldValue<DateTimeOffset>(30)),
            };
        }
        var post = new PostSourceProcessedPostModel
        {
            PostId = reader.GetGuid(0),
            Revision = reader.GetInt32(1),
            FirstSeenAt = reader.GetFieldValue<DateTimeOffset>(2),
            Title = reader.GetString(3),
            Url = reader.GetString(4),
            Type = StoredKind(reader.GetString(32)),
            Status = Enum.Parse<PostStatus>(reader.GetString(33), true),
            PostedAt = Text(34),
            Language = Text(35),
            PipelineId = Id(36),
            ImageUrl = Text(37),
            GoneAt = reader.IsDBNull(38) ? null : reader.GetFieldValue<DateTimeOffset>(38),
            Tags = tags,
            Extraction = extraction,
        };
        return new ProcessedPostModel
        {
            Post = post,
            TagsInference = Attempt(post.PostId, Number(20), Id(18)),
            ExtractionInference = Attempt(post.PostId, Number(31), Id(29)),
            ExtractionAnswer = Text(25),
        };
    }

    private static AttemptKeyModel? Attempt(Guid postId, int? revision, Guid? inferenceId) =>
        revision is { } number && inferenceId is { } id
            ? new AttemptKeyModel { Subject = $"{PostTagsConstants.SubjectPrefix}{postId:D}@{number}", InferenceId = id }
            : null;

    /// <summary>Splits the stored <c>{provider}/{model}</c> route into its provider and model.</summary>
    private static ProcessedAnswerModel Answer(string? route, int? promptVersion, DateTimeOffset at)
    {
        var slash = route?.IndexOf('/', StringComparison.Ordinal) ?? -1;
        return new ProcessedAnswerModel
        {
            Provider = slash > 0 ? route![..slash] : null,
            Model = slash > 0 ? route![(slash + 1)..] : route,
            PromptVersion = promptVersion,
            AnsweredAt = at,
        };
    }

    private static IReadOnlyList<ProcessedFlagModel> Flags(string json)
    {
        using var document = JsonDocument.Parse(json);
        return [.. document.RootElement.EnumerateArray().Where(flag => flag.ValueKind == JsonValueKind.Object)
            .Select(flag => new ProcessedFlagModel(Str(flag, "field") ?? "", Str(flag, "reason") ?? "", Str(flag, "proposed")))];
    }

    private static ProcessedEventSummary EventSummary(string json)
    {
        using var document = JsonDocument.Parse(json);
        var answer = document.RootElement;
        var name = Child(answer, "name");
        var place = Child(answer, "place");
        return new ProcessedEventSummary
        {
            Name = Str(name, "en"),
            OriginalName = Str(name, "original"),
            EditionLabel = Str(answer, "editionLabel"),
            Occurrences = [.. Items(answer, "occurrences").Select(run =>
                new ProcessedOccurrenceModel(Str(run, "starts"), Str(run, "ends"), Str(run, "precisionLevel"), Str(run, "certaintyType")))],
            Venue = Str(place, "venue"),
            City = Str(place, "city"),
            Country = Str(place, "country"),
            FormatType = Str(answer, "formatType"),
            AccessType = Str(answer, "accessType"),
            Prices = [.. Items(answer, "prices").Select(price => new ProcessedPriceModel(Dec(price, "amount"), Str(price, "currency"), Str(price, "label")))],
            Status = Str(answer, "status"),
            Languages = [.. Items(answer, "languages").Select(language => Str(language, "code")).OfType<string>()],
        };
    }

    private static ProcessedListingSummary ListingSummary(string json)
    {
        using var document = JsonDocument.Parse(json);
        var answer = document.RootElement;
        var price = Child(answer, "price");
        var space = Child(answer, "space");
        var item = Child(answer, "item");
        var location = Child(answer, "location");
        return new ProcessedListingSummary
        {
            OfferType = Str(answer, "offerType"),
            PropertyType = Str(answer, "propertyType"),
            Space = space.ValueKind == JsonValueKind.Object
                ? new ProcessedListingSpace(Str(space, "useType"), Str(space, "level"), Str(space, "commercialType")) : null,
            Price = price.ValueKind == JsonValueKind.Object
                ? new ProcessedPriceModel(Dec(price, "amount"), Currency(Str(price, "currencyType")), Period(Str(price, "periodType")))
                {
                    BasisType = Str(price, "basisType"),
                }
                : null,
            Rooms = Dec(item, "rooms") is { } rooms ? (int)rooms : null,
            AreaM2 = Child(item, "areaM2") is { ValueKind: JsonValueKind.Object } areas ? Dec(areas, "total") : Dec(item, "areaM2"),
            Floor = Int(item, "floor"),
            BuildingFloors = Int(item, "floors"),
            District = Str(location, "district"),
            City = Str(location, "city"),
        };
    }

    /// <summary>Names a listing price's currency as the card shows it: the code in capitals, none for an unsure one (an answer
    /// of the first version wrote the code itself).</summary>
    private static string? Currency(string? currency) => currency is null or "unsure" ? null : currency.ToUpperInvariant();

    private static string? Period(string? period) => period == "unsure" ? null : period;
}
