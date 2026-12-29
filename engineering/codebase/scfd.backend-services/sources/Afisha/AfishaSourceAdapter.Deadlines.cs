using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;

public sealed partial class AfishaSourceAdapter : IApplicationDeadlineMapper
{
    /// <inheritdoc />
    public string Reader => "afisha";

    /// <inheritdoc />
    public ApplicationDeadline? Map(JsonElement evidence)
    {
        var stated = SourceJson.Property(evidence, "applicationDeadlineEvidence");

        return stated.ValueKind == JsonValueKind.Object
            ? new(SourceJson.TextOrNumber(stated, "date"), SourceJson.TextOrNumber(stated, "raw"), CallStatus.Unknown)
            : null;
    }
}
