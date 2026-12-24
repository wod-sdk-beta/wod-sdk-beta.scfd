using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Creates the errors of a plan target the store or the source's adapter stands against.</summary>
/// <remarks>Each carries a code, because the sync's log event names codes and no text.</remarks>
internal static class PipelinePlanErrors
{
    /// <summary>Creates the error for a plan whose source no registered adapter serves.</summary>
    /// <param name="contentSourceKey">The source's key.</param>
    public static AppError NoAdapter(string contentSourceKey) =>
        Error("NoAdapter", nameof(PipelinePlanDeclaration.ContentSourceKey),
            $"A pipeline plan names content source {contentSourceKey}, which no adapter of this host serves.");

    /// <summary>Creates the error for an operation the source's adapter has no steps for.</summary>
    /// <param name="targetKey">The target's key.</param>
    /// <param name="type">The operation's work kind.</param>
    public static AppError UnsupportedOperation(string targetKey, WorkType type) =>
        Error("UnsupportedOperation", nameof(PipelineOperationSpec.Type), $"Target {targetKey}: the source's adapter plans no {type} work.");

    /// <summary>Creates the error for a URL or limits the source's adapter refuses.</summary>
    /// <param name="targetKey">The target's key.</param>
    /// <param name="cause">The adapter's error.</param>
    public static AppError Refused(string targetKey, AppError cause) =>
        Error("RefusedByAdapter", nameof(PipelineTargetSpec.Url), $"Target {targetKey}: {cause.Message}");

    /// <summary>Creates the error for a URL another pipeline of the source holds.</summary>
    /// <param name="targetKey">The target's key.</param>
    /// <param name="holder">The target or pipeline that holds the URL.</param>
    public static AppError RouteTaken(string targetKey, string holder) =>
        Error("RouteTaken", nameof(PipelineTargetSpec.Url), $"Target {targetKey}: {holder} already starts from its URL.");

    /// <summary>Creates the error for a new key over the selection of a target the plan dropped.</summary>
    /// <param name="targetKey">The new target's key.</param>
    /// <param name="storedKey">The stored target's key.</param>
    public static AppError SelectionTaken(string targetKey, string storedKey) =>
        Error("SelectionTaken", nameof(PipelineTargetSpec.Key),
            $"Target {targetKey} selects what the stored target {storedKey} selects, which the plan dropped. Keep the key {storedKey}.");

    /// <summary>Creates the error for a selection that changed under a stored key.</summary>
    /// <param name="targetKey">The target's key.</param>
    public static AppError SelectionChanged(string targetKey) =>
        Error("SelectionChanged", nameof(PipelineTargetSpec.Selection),
            $"Target {targetKey} selects something else than the stored target of that key. Give the new selection a new key.");

    private static AppError Error(string code, string property, string message) =>
        ValidationError.From([new FieldError { Property = property, Code = code, Message = message }]);
}
