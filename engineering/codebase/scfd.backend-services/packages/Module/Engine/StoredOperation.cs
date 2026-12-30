using System.Text.Json;
using WoD.Sdk.Beta.Be.Data.Postgres.Text;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Represents one operation as <c>step_attempts.operations</c> keeps it.</summary>
/// <param name="Key">The operation's stable key.</param>
/// <param name="StartedAtUtc">When the operation began.</param>
/// <param name="FinishedAtUtc">When the operation ended, if it has.</param>
/// <param name="Result">The measured outcome, if the operation has ended.</param>
internal sealed record StoredOperation(
    string Key,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? FinishedAtUtc,
    StoredOperation.Outcome? Result)
{
    /// <summary>Writes the operations as the column's JSON.</summary>
    internal static string Write(IEnumerable<RunOperationModel> operations) => StoreJson.Write(operations.Select(operation =>
        new StoredOperation(operation.Key, operation.StartedAtUtc, operation.FinishedAtUtc, Outcome.Of(operation.Result))));

    /// <summary>Reads the operations from the column's JSON.</summary>
    internal static RunOperationModel[] Read(IEnumerable<StoredOperation> operations) =>
        [.. operations.Select(stored =>
            new RunOperationModel(stored.Key, stored.StartedAtUtc, stored.FinishedAtUtc, stored.Result?.ToResult()))];

    /// <summary>Represents an ended operation's outcome, its sentence with the key and the arguments beside it.</summary>
    internal sealed record Outcome(
        StepOperationStatus Status,
        int? Input,
        int? Output,
        string? Message,
        int? HttpStatus,
        string? MessageKey,
        JsonElement? MessageArgs)
    {
        /// <summary>Returns the stored form of a result, or null while the operation runs.</summary>
        internal static Outcome? Of(StepOperationResult? result)
        {
            if (result is null)
                return null;

            (string? key, string? arguments) = StoredSentence.Columns(result.Message);

            return new(result.Status, result.Input, result.Output, result.Message?.Text, result.HttpStatus, key,
                arguments is null ? null : JsonElement.Parse(arguments));
        }

        /// <summary>Returns the result a contract reads.</summary>
        internal StepOperationResult ToResult() => new(Status, Input, Output,
            Message is null ? null : StoredSentence.Read(Message, MessageKey, MessageArgs?.GetRawText()), HttpStatus);
    }
}
