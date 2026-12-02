namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Holds the names the subject layer shares with hosts, the store and its readers.</summary>
public static class SubjectConstants
{
    /// <summary>The host configuration section of <see cref="SubjectOptions"/>.</summary>
    public const string SectionName = "Scfd:Subjects";

    /// <summary>The <c>scfd.post_work</c> kind that queues a post's resolution once a done extraction lands.</summary>
    public const string WorkKind = "subject-resolve";

    /// <summary>The subject type of an organized thing with dates and a place; one record across its editions.</summary>
    public const string EventType = "event";

    /// <summary>The subject type of an offered good, property, vehicle or service; one record across authors and sites.</summary>
    public const string ListingType = "listing";

    /// <summary>Gets the relation roles (scfd-entity-model #3.1), plus <c>unsure</c> when the extraction chose none.</summary>
    public static IReadOnlyList<string> Roles { get; } = ["announcement", "update", "report", "mention", "unsure"];

    /// <summary>Gets the cadences an event can take, most frequent last.</summary>
    public static IReadOnlyList<string> Cadences { get; } = ["annual", "semiannual", "quarterly", "monthly", "irregular", "unknown"];

    /// <summary>Gets the statuses an occurrence can take.</summary>
    public static IReadOnlyList<string> OccurrenceStatuses { get; } = ["scheduled", "cancelled", "postponed", "held", "unknown"];
}
