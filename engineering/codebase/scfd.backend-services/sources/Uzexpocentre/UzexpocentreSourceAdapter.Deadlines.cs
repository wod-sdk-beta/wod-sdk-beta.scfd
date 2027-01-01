using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

public sealed partial class UzexpocentreSourceAdapter : IApplicationDeadlineMapper
{
    /// <inheritdoc />
    public string Reader => "uzexpocentre";

    /// <inheritdoc />
    public ApplicationDeadline? Map(JsonElement evidence)
    {
        return new(SourceJson.TextOrNumber(evidence, "applicationDeadline"), null, CallStatus.Unknown);
    }
}
