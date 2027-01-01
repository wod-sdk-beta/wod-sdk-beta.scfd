using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Creates the errors of a plan target the store or the source's adapter stands against.</summary>
/// <remarks>Each carries a code, because the sync's log event names codes and no text.</remarks>
internal static class PipelinePlanErrors
{
    /// <summary>Creates the error for a plan whose source no reader is bound to.</summary>
    /// <param name="contentSourceKey">The source's key.</param>
    public static AppError NoAdapter(string contentSourceKey)
    {
        return Error("NoAdapter", nameof(PipelinePlanDeclaration.ContentSourceKey),
            $"Content source {contentSourceKey}: a pipeline plan declares operations of it, and no reader is bound to it.");
    }

    /// <summary>Creates the error for an operation the source's reader has no steps for.</summary>
    /// <param name="contentSourceKey">The source's key.</param>
    /// <param name="targetKey">The target's key.</param>
    /// <param name="readerKey">The key of the reader bound to the source.</param>
    /// <param name="type">The operation's work kind.</param>
    public static AppError UnsupportedOperation(
        string contentSourceKey,
        string targetKey,
        string readerKey,
        WorkType type)
    {
        return Error("UnsupportedOperation", nameof(PipelineOperationSpec.Type),
            $"Content source {contentSourceKey}: the target {targetKey} declares {type}, which its reader {readerKey} does not support.");
    }

    /// <summary>Creates the error for an operation one of whose steps no broker runs.</summary>
    /// <param name="contentSourceKey">The source's key.</param>
    /// <param name="targetKey">The target's key.</param>
    /// <param name="readerKey">The key of the reader bound to the source.</param>
    /// <param name="stepKey">The step's key.</param>
    public static AppError MissingStep(
        string contentSourceKey,
        string targetKey,
        string readerKey,
        string stepKey)
    {
        return Error("MissingStep", nameof(PipelineOperationSpec.Type),
            $"Content source {contentSourceKey}: the target {targetKey} needs the step {stepKey} of its reader {readerKey}, which no broker runs.");
    }

    /// <summary>Creates the error for a URL or limits the source's adapter refuses.</summary>
    /// <param name="targetKey">The target's key.</param>
    /// <param name="cause">The adapter's error.</param>
    public static AppError Refused(string targetKey, AppError cause)
    {
        return Error("RefusedByAdapter", nameof(PipelineTargetSpec.Url), $"Target {targetKey}: {cause.Message}");
    }

    /// <summary>Creates the error for a URL another pipeline of the source holds.</summary>
    /// <param name="targetKey">The target's key.</param>
    /// <param name="holder">The target or pipeline that holds the URL.</param>
    public static AppError RouteTaken(string targetKey, string holder)
    {
        return Error("RouteTaken", nameof(PipelineTargetSpec.Url), $"Target {targetKey}: {holder} already starts from its URL.");
    }

    /// <summary>Creates the error for a new key over the selection of a target the plan dropped.</summary>
    /// <param name="targetKey">The new target's key.</param>
    /// <param name="storedKey">The stored target's key.</param>
    public static AppError SelectionTaken(string targetKey, string storedKey)
    {
        return Error("SelectionTaken", nameof(PipelineTargetSpec.Key),
            $"Target {targetKey} selects what the stored target {storedKey} selects, which the plan dropped. Keep the key {storedKey}.");
    }

    /// <summary>Creates the error for a selection that changed under a stored key.</summary>
    /// <param name="targetKey">The target's key.</param>
    public static AppError SelectionChanged(string targetKey)
    {
        return Error("SelectionChanged", nameof(PipelineTargetSpec.Selection),
            $"Target {targetKey} selects something else than the stored target of that key. Give the new selection a new key.");
    }

    private static AppError Error(
        string code,
        string property,
        string message)
    {
        return ValidationError.From([new FieldError { Property = property, Code = code, Message = message }]);
    }
}
