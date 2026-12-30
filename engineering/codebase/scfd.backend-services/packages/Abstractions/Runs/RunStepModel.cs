namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Represents what one step of a run did, over the operations of every attempt.</summary>
/// <param name="Key">The operation's stable key.</param>
/// <param name="Completed">The operations that finished.</param>
/// <param name="Failed">The operations that did not succeed.</param>
/// <param name="Skipped">The operations that were not carried out.</param>
/// <param name="Running">The operations under way.</param>
/// <param name="Interrupted">The operations cut off, those an ended attempt left open included.</param>
/// <param name="Input">The items that went in; null when no operation measured it.</param>
/// <param name="Output">The items that came out; null when no operation measured it.</param>
/// <param name="Elapsed">The durations of the ended operations, added up.</param>
/// <param name="StartedAtUtc">When the first operation began.</param>
/// <param name="FinishedAtUtc">When the last operation ended; null while one runs.</param>
public sealed record RunStepModel(
    string Key,
    int Completed,
    int Failed,
    int Skipped,
    int Running,
    int Interrupted,
    long? Input,
    long? Output,
    TimeSpan Elapsed,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? FinishedAtUtc);
