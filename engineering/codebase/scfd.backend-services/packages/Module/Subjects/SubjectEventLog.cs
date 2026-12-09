using System.Text.Json;
using System.Text.Json.Nodes;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Represents a subject as it was before a change: what the change feed compares against.</summary>
/// <param name="Status">The subject's status.</param>
/// <param name="Cadence">The event's cadence.</param>
/// <param name="Price">The listing's price spread and the event's prices; compared by value, since jsonb reorders keys.</param>
/// <param name="Occurrences">Each occurrence's state, by id.</param>
internal sealed record SubjectSnapshot(SubjectStatus Status, string Cadence, JsonObject Price, IReadOnlyDictionary<Guid, OccurrenceModel> Occurrences);

/// <summary>Turns what resolution and the operator's corrections change into the subject change feed
/// (<c>scfd.subject_events</c>, 015), appended in the changing transaction.</summary>
/// <remarks>
///   - a snapshot taken before a change is compared with the rows after it: a new subject is <c>subject.created</c>; a new
///     real occurrence <c>occurrence.added</c>; a predicted one that turned real <c>occurrence.confirmed</c>; a real one
///     whose dates, status or place moved <c>occurrence.updated</c>; a new predicted one <c>occurrence.predicted</c>,
///     naming the prediction it replaces; a prediction gone with no replacement <c>occurrence.removed</c>; the subject's
///     status, cadence or prices <c>subject.updated</c>
///   - a merge appends <c>subject.merged</c> for the subject merged away, then the one that stays as compared; a split
///     appends <c>subject.split</c> for each subject of the pair
///   - payloads carry names, dates, statuses and places, never post text
/// </remarks>
internal static class SubjectEventLog
{
    /// <summary>Takes the state the feed compares a change against.</summary>
    internal static SubjectSnapshot Take(SubjectEntity subject, IEnumerable<OccurrenceEntity> rows) =>
        new(subject.Status, subject.Cadence, Price(subject), rows.ToDictionary(row => row.Id, Model));

    /// <summary>Lists the events a change made, in the order a consumer applies them.</summary>
    /// <param name="before">The state before the change; null for a subject the change created.</param>
    /// <param name="subject">The subject after the change.</param>
    /// <param name="rows">Its occurrences after the change; rows <paramref name="changes"/> removed are skipped.</param>
    /// <param name="postId">The post whose resolution made the change.</param>
    /// <param name="at">When.</param>
    /// <param name="changes">The occurrences the change removed; none when null.</param>
    internal static List<SubjectEventEntity> Diff(SubjectSnapshot? before, SubjectEntity subject, IEnumerable<OccurrenceEntity> rows, Guid? postId,
        DateTimeOffset at, OccurrenceChanges? changes = null)
    {
        var events = new List<SubjectEventEntity>();
        if (before is null)
            events.Add(Event(SubjectEventType.SubjectCreated, subject, postId, at));

        var known = before?.Occurrences ?? new Dictionary<Guid, OccurrenceModel>();
        var live = rows.Where(row => changes?.IsRemoved(row) != true && row.SubjectId == subject.Id).OrderBy(row => row.Starts).ThenBy(row => row.Id).ToList();
        var liveIds = live.Select(row => row.Id).ToHashSet();
        var withdrawn = new Queue<OccurrenceModel>(known.Values.Where(old => old.IsPredicted && !liveIds.Contains(old.Id))
            .OrderBy(old => old.Starts).ThenBy(old => old.Id));
        foreach (var row in live)
        {
            var now = Model(row);

            if (!known.TryGetValue(row.Id, out var old))
            {
                if (!now.IsPredicted)
                    events.Add(Event(SubjectEventType.OccurrenceAdded, subject, postId, at, now));
                else
                    events.Add(Event(SubjectEventType.OccurrencePredicted, subject, postId, at, now,
                        replaces: withdrawn.TryDequeue(out var replaced) ? replaced.Id : null));
                continue;
            }

            var updates = Updates(old, now);
            if (old.IsPredicted && !now.IsPredicted)
                events.Add(Event(SubjectEventType.OccurrenceConfirmed, subject, postId, at, now, old, updates));
            else if (!now.IsPredicted && updates.Count > 0)
                events.Add(Event(SubjectEventType.OccurrenceUpdated, subject, postId, at, now, old, updates));
        }
        foreach (var gone in withdrawn.Concat(known.Values.Where(old => !old.IsPredicted && !liveIds.Contains(old.Id))))
            events.Add(Event(SubjectEventType.OccurrenceRemoved, subject, postId, at, gone));

        if (before is not null)
        {
            var changed = new List<SubjectEventUpdateType>();
            if (before.Status != subject.Status)
                changed.Add(SubjectEventUpdateType.Status);
            if (before.Cadence != subject.Cadence)
                changed.Add(SubjectEventUpdateType.Cadence);
            if (!JsonNode.DeepEquals(before.Price, Price(subject)))
                changed.Add(SubjectEventUpdateType.Price);
            if (changed.Count > 0)
                events.Add(Event(SubjectEventType.SubjectUpdated, subject, postId, at, changes: changed));
        }

        return events;
    }

    /// <summary>Builds the event of a subject merged into another.</summary>
    internal static SubjectEventEntity Merged(SubjectEntity from, Guid into, DateTimeOffset at) =>
        Event(SubjectEventType.SubjectMerged, from, null, at, related: into);

    /// <summary>Builds the event of a subject an operator keeps apart from another.</summary>
    internal static SubjectEventEntity Split(SubjectEntity subject, Guid other, DateTimeOffset at) =>
        Event(SubjectEventType.SubjectSplit, subject, null, at, related: other);

    /// <summary>Appends events inside the changing transaction.</summary>
    internal static async Task AppendAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, IEnumerable<SubjectEventEntity> events,
        CancellationToken ct)
    {
        foreach (var row in events)
            await connection.ExecuteAsync(transaction, """
                INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,domain,type,occurrence_id,post_id,occurred_at,payload)
                VALUES(@event,@subject,@subjectType,@domain,@type,@occurrence,@post,@at,CAST(@payload AS jsonb))
                """, ct, ("event", row.Id), ("subject", row.SubjectId), ("subjectType", row.SubjectType),
                ("domain", row.Domain), ("type", SubjectJson.Wire(row.Type)), ("occurrence", row.OccurrenceId), ("post", row.PostId), ("at", row.At),
                ("payload", row.Payload.ToJsonString()));
    }

    /// <summary>Returns an occurrence as the contract shows it.</summary>
    internal static OccurrenceModel Model(OccurrenceEntity row) => new()
    {
        Id = row.Id, Label = row.Label, Starts = row.Starts, Ends = row.Ends, PrecisionLevel = SubjectJson.Read<DatePrecisionLevel>(row.Precision), CertaintyType = SubjectJson.Read<DateCertaintyType>(row.Certainty),
        IsPredicted = row.IsPredicted, Status = row.Status, Place = Place(row.Place),
    };

    /// <summary>Returns a stored place as the contract shows it; null when it names nothing.</summary>
    internal static OccurrencePlaceModel? Place(JsonObject? place)
    {
        if (place is null)
            return null;

        var model = new OccurrencePlaceModel
        {
            Venue = SubjectJson.Text(place, "venue"), City = SubjectJson.Text(place, "city"), Country = SubjectJson.Text(place, "country"),
        };
        return model is { Venue: null, City: null, Country: null } ? null : model;
    }

    /// <summary>Names what moved between two states of one occurrence: <c>dates</c>, <c>status</c>, <c>place</c>.</summary>
    internal static List<SubjectEventUpdateType> Updates(OccurrenceModel old, OccurrenceModel now)
    {
        var changes = new List<SubjectEventUpdateType>();
        if (old.Starts != now.Starts || old.Ends != now.Ends || old.PrecisionLevel != now.PrecisionLevel || old.CertaintyType != now.CertaintyType)
            changes.Add(SubjectEventUpdateType.Dates);
        if (old.Status != now.Status)
            changes.Add(SubjectEventUpdateType.Status);
        if (old.Place != now.Place)
            changes.Add(SubjectEventUpdateType.Place);

        return changes;
    }

    private static JsonObject Price(SubjectEntity subject) => new()
    {
        ["priceSpread"] = subject.Facts["priceSpread"]?.DeepClone(), ["prices"] = subject.Facts["prices"]?.DeepClone(),
    };

    private static SubjectEventEntity Event(SubjectEventType type, SubjectEntity subject, Guid? postId, DateTimeOffset at, OccurrenceModel? occurrence = null,
        OccurrenceModel? previous = null, IReadOnlyList<SubjectEventUpdateType>? changes = null, Guid? related = null, Guid? replaces = null)
    {
        var payload = new JsonObject { ["name"] = subject.Name, ["status"] = SubjectJson.Wire(subject.Status), ["cadenceType"] = subject.Cadence };
        if (occurrence is not null)
            payload["occurrence"] = JsonSerializer.SerializeToNode(occurrence, SubjectJson.Options);
        if (previous is not null)
            payload["previous"] = JsonSerializer.SerializeToNode(previous, SubjectJson.Options);
        if (changes is { Count: > 0 })
            payload["updates"] = new JsonArray([.. changes.Select(change => (JsonNode?)JsonValue.Create(SubjectJson.Wire(change)))]);
        if (related is { } relatedId)
            payload["relatedSubjectId"] = relatedId.ToString("D");
        if (replaces is { } replacedId)
            payload["replacesOccurrenceId"] = replacedId.ToString("D");

        return new SubjectEventEntity
        {
            Id = Guid.CreateVersion7(at), Type = type, SubjectId = subject.Id, SubjectType = subject.SubjectType, Domain = subject.PrimaryDomain,
            OccurrenceId = occurrence?.Id, PostId = postId, At = at, Payload = payload,
        };
    }
}
