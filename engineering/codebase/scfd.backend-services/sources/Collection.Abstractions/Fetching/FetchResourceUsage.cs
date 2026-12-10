namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Represents what fetching spent: the requests sent, the bytes read and the estimated cost.</summary>
public sealed record FetchResourceUsage
{
    /// <summary>Gets the requests sent.</summary>
    public long Requests { get; init; }

    /// <summary>Gets the bytes read.</summary>
    public long Bytes { get; init; }

    /// <summary>Gets the estimated cost (USD).</summary>
    public decimal EstimatedUsd { get; init; }
}
