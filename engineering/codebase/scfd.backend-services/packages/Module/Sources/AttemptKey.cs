namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Names one answer's attempt: the inference log's subject for the post revision it answered, and the
/// attempt's id.</summary>
internal sealed record AttemptKey(string Subject, Guid InferenceId);
