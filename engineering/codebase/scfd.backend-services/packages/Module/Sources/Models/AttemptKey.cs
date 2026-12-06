namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Models;

/// <summary>Represents the key of one answer's attempt: the inference log's subject for the post revision it answered, and the
/// attempt's id.</summary>
/// <param name="Subject">The inference log's subject for the post revision.</param>
/// <param name="InferenceId">The attempt's identifier.</param>
internal sealed record AttemptKey(string Subject, Guid InferenceId);
