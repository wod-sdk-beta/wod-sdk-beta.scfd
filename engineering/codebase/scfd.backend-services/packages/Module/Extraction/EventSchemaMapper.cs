using System.Text.Json;
using System.Text.Json.Nodes;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Extraction;

/// <summary>Maps an extracted event into the deterministic consumer payload without inventing missing fields.</summary>
public static class EventSchemaMapper
{
    /// <summary>Holds the payload's wire options: camelCase names and enums, keeping nulls.</summary>
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new StrictEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Maps an event envelope with no site deadline mappers, so its typed dates state every deadline.</summary>
    /// <param name="envelope">The deterministic base-envelope reading.</param>
    /// <returns>The <c>wod.event.v1</c> payload.</returns>
    public static JsonElement? Map(PostEnvelope envelope)
    {
        return Map(envelope, ApplicationDeadlineMappers.None);
    }

    /// <summary>Maps an event envelope into <c>wod.event.v1</c>, or returns null for another post kind.</summary>
    /// <param name="envelope">The deterministic base-envelope reading.</param>
    /// <param name="deadlineMappers">Read a deadline from the reader's evidence when no typed date states one.</param>
    /// <returns>The <c>wod.event.v1</c> payload.</returns>
    public static JsonElement? Map(PostEnvelope envelope, ApplicationDeadlineMappers deadlineMappers)
    {
        if (envelope.Type != PostType.Event) return null;

        var payload = JsonSerializer.SerializeToNode(new
        {
            schema = PostEnvelopeConstants.EventSchema,
            title = envelope.Title,
            description = envelope.Text,
            starts = Date(envelope, DateRoleType.Start),
            ends = Date(envelope, DateRoleType.End),
            deadlines = Deadlines(envelope, deadlineMappers),
            postedAt = envelope.PostedAt,
            organizer = envelope.FieldSources.ContainsKey("organizer") ? envelope.Author : null,
            place = envelope.Location,
            offers = envelope.Prices,
            contacts = envelope.Contacts,
            sourceTags = envelope.SourceTags,
            links = envelope.Links,
            media = envelope.Media,
            language = envelope.Language,
            kind = envelope.FormatType,
            schemaOrg = envelope.Extras.TryGetValue("schemaOrg", out var original) ? (JsonElement?)original : null,
            mapping = new
            {
                schema = PostEnvelopeConstants.EventSchema,
                norm = envelope.Extraction.NormVersion,
                rules = envelope.Extraction.RulesVersion,
                parser = envelope.FieldSources.TryGetValue("type", out var type) ? type.Rule : null,
            },
        }, Options)!.AsObject();
        if (EnglishTitle(envelope) is { } english)
            payload.Insert(payload.IndexOf("title") + 1, "titles",
                JsonSerializer.SerializeToNode(new[] { new { text = english, language = "en", machine = true } }, Options));

        return JsonSerializer.SerializeToElement(payload, Options);
    }

    /// <summary>Reads the English title the post-tags pass wrote, trimmed; null when the post has none.</summary>
    private static string? EnglishTitle(PostEnvelope envelope)
    {
        return PostTagsOverlay.TitleEn(envelope.Extras)?.Trim() is { Length: > 0 } english ? english : null;
    }

    /// <summary>Renders the first date of a role as <c>{ value, precisionLevel, certaintyType }</c>.</summary>
    private static object? Date(PostEnvelope envelope, DateRoleType role)
    {
        var date = envelope.Dates.FirstOrDefault(value => value.RoleType == role);
        return date is null ? null : new
        {
            value = date.Value, precisionLevel = date.PrecisionLevel.ToString().ToLowerInvariant(), certaintyType = date.CertaintyType ?? DateCertaintyType.Stated,
        };
    }

    /// <summary>Lists the stated application deadlines, empty when none is stated.</summary>
    private static object[] Deadlines(PostEnvelope envelope, ApplicationDeadlineMappers deadlineMappers)
    {
        var dates = envelope.Dates.Where(value => value.RoleType == DateRoleType.Deadline).ToList();
        if (dates.Count == 0 && envelope.Extras.TryGetValue("schemaOrg", out var node) && deadlineMappers.Read(node) is { } stored)
            dates.Add(stored);

        return dates.Select(date => (object)new
        {
            kind = "application", value = date.Value, precisionLevel = date.PrecisionLevel.ToString().ToLowerInvariant(), raw = date.Raw,
            status = date.Status ?? CallStatus.Unknown,
        }).ToArray();
    }
}
