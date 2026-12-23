namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Represents what the pipeline plans stored, as counts, and the stored targets no plan declares.</summary>
internal sealed record PipelinePlanSyncOutcome
{
    /// <summary>Gets the number of targets that got a new pipeline.</summary>
    public int Added { get; init; }

    /// <summary>Gets the number of targets whose pipeline was adopted or changed.</summary>
    public int Updated { get; init; }

    /// <summary>Gets the undeclared targets, as <c>{source key}/{target key}</c> in key order.</summary>
    public IReadOnlyList<string> Undeclared { get; init; } = [];
}
