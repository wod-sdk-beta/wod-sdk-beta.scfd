using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;

public sealed partial class CraftfairSourceAdapter : IApplicationDeadlineMapper
{
    /// <inheritdoc />
    public string Reader => "craftfair";

    /// <inheritdoc />
    public ApplicationDeadline? Map(JsonElement evidence)
    {
        return new(SourceJson.TextOrNumber(evidence, "applicationDeadline"),
            SourceJson.TextOrNumber(evidence, "applicationDeadlineRaw"),
            Status(SourceJson.TextOrNumber(evidence, "applicationStatusRaw")));
    }

    /// <summary>Reads a status badge: "closed" wins over "open"; anything else stays unknown.</summary>
    private static CallStatus Status(string? raw)
    {
        return raw is null ? CallStatus.Unknown
            : raw.Contains("closed", StringComparison.OrdinalIgnoreCase) ? CallStatus.Closed
            : raw.Contains("open", StringComparison.OrdinalIgnoreCase) ? CallStatus.Open
            : CallStatus.Unknown;
    }
}
