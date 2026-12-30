namespace WoD.Sdk.Beta.Be.Scfd.Module.Store;

/// <summary>Represents what the self-test read of the database before and after migrating.</summary>
/// <param name="ServerVersion">The server's <c>server_version_num</c>, such as <c>190000</c>.</param>
/// <param name="Encoding">The database's encoding, such as <c>UTF8</c>.</param>
/// <param name="IsTrigramAvailable">Whether the server offers <c>pg_trgm</c>.</param>
/// <param name="TrigramCount">How many trigrams <c>show_trgm('привет')</c> returned; null before migrating.</param>
internal sealed record StoreProbe(
    int ServerVersion,
    string Encoding,
    bool IsTrigramAvailable,
    int? TrigramCount)
{
    /// <summary>Gets the schema holding <c>pg_trgm</c> when the search path misses it; null otherwise.</summary>
    public string? TrigramSchemaOffPath { get; init; }

    /// <summary>Gets how many transaction ids the server lacks to pass <c>scfd.subject_events</c>; 0 when none.</summary>
    public long SubjectEventsAhead { get; init; }

    /// <summary>Gets how many transaction ids the server lacks to pass <c>scfd.subscription_event</c>; 0 when none.</summary>
    public long SubscriptionEventsAhead { get; init; }
}
