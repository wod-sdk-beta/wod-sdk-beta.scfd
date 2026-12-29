using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a source's newest run that a refusal or a challenge stopped.</summary>
public sealed record ContentSourceRefusalModel
{
    /// <summary>Gets when the run finished, else when it was queued (UTC).</summary>
    public required DateTimeOffset At { get; init; }

    /// <summary>Gets what the host answered.</summary>
    public required FetchOutcomeType OutcomeType { get; init; }

    /// <summary>Gets the run's last progress message.</summary>
    public LocalizableText? Message { get; init; }
}
