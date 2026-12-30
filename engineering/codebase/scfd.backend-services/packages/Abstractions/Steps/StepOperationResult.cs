using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents the result of one operation in a work item.</summary>
/// <param name="Status">How the operation ended.</param>
/// <param name="Input">The number of inputs, when measured.</param>
/// <param name="Output">The number of outputs, when measured.</param>
/// <param name="Message">A short operator-safe result, without response bodies or credentials.</param>
/// <param name="HttpStatus">The HTTP status for a fetch operation, when available.</param>
public sealed record StepOperationResult(
    StepOperationStatus Status = StepOperationStatus.Completed,
    int? Input = null,
    int? Output = null,
    LocalizableText? Message = null,
    int? HttpStatus = null);
