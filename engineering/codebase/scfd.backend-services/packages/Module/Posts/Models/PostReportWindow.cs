namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;

/// <summary>Represents the window a report of an AI pass counts.</summary>
/// <param name="SinceUtc">The window's start; the last seven days when omitted.</param>
internal sealed record PostReportWindow(DateTimeOffset? SinceUtc);
