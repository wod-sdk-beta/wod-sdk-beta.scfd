namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Bounds how far ahead of the store's clock evidence about a link may be dated.</summary>
internal static class PostEvidenceRules
{
    /// <summary>Holds how far a caller's clock may run ahead of the store's.</summary>
    internal static readonly TimeSpan MaxClockLead = TimeSpan.FromMinutes(5);

    /// <summary>Tells whether a time lies further ahead of the store's clock than a caller's clock may run.</summary>
    internal static bool IsAhead(DateTimeOffset? at, DateTimeOffset now) => at > now + MaxClockLead;

    /// <summary>Returns the refusal of a time that lies too far ahead; it names the field, never the value.</summary>
    internal static string AheadMessage(string field) => $"{field} is more than {MaxClockLead.TotalMinutes:0} minutes ahead of the store's clock.";
}
