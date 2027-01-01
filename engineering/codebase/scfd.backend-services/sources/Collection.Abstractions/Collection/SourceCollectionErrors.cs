using System.Text;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Turns a refused or failed read into the kernel's <see cref="AppError"/>.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Abstractions/README.md</c>.</remarks>
public static class SourceCollectionErrors
{
    /// <summary>The metadata key of the error's code.</summary>
    public const string CodeKey = "code";

    /// <summary>The metadata key of the read's typed <see cref="SourceFailure"/>.</summary>
    public const string FailureKey = "failure";

    /// <summary>The code of a page that shows its content only through JavaScript, or of a missing renderer.</summary>
    public const string RenderRequiredCode = "render_required";

    /// <summary>The code of a malformed request.</summary>
    public const string InvalidRequestCode = "invalid_request";

    /// <summary>Creates the error a refused or failed read maps to.</summary>
    /// <param name="outcome">The read's outcome; never <see cref="FetchOutcomeType.Ok"/>.</param>
    /// <param name="retryAfter">The wait before asking again, when the read named one.</param>
    /// <param name="message">The read's message; a default names the outcome.</param>
    /// <param name="challenge">The challenge kind, when the host answered one.</param>
    /// <param name="evidence">What the read saw; empty by default.</param>
    /// <returns>The error, with its code and <see cref="SourceFailure"/> in <see cref="AppError.Metadata"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The outcome is <c>Ok</c> or undefined.</exception>
    public static AppError FromOutcome(
        FetchOutcomeType outcome,
        TimeSpan? retryAfter = null,
        string? message = null,
        ChallengeType? challenge = null,
        SourceFailureEvidence? evidence = null)
    {
        if (outcome == FetchOutcomeType.Ok)
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful read is not an error.");

        return FromFailure(new SourceFailure
        {
            OutcomeType = outcome, ChallengeType = challenge, RetryAfter = retryAfter, Evidence = evidence ?? new(),
        }, message);
    }

    /// <summary>Creates the error of a failed read.</summary>
    /// <param name="failure">Why the read failed; its wait is kept only for an outcome that names one.</param>
    /// <param name="message">The read's message; a default names the outcome.</param>
    /// <returns>The error, with its code and the failure in <see cref="AppError.Metadata"/>.</returns>
    public static AppError FromFailure(SourceFailure failure, string? message)
    {
        ArgumentNullException.ThrowIfNull(failure);
        var outcome = failure.OutcomeType;
        var type = outcome switch
        {
            FetchOutcomeType.Gone => AppErrorType.NotFound,
            FetchOutcomeType.RobotsDisallowed or FetchOutcomeType.Restricted or FetchOutcomeType.NotApproved => AppErrorType.Forbidden,
            _ => AppErrorType.ExternalUnavailable,
        };
        var code = outcome is FetchOutcomeType.RenderRequired or FetchOutcomeType.CapabilityUnavailable ? RenderRequiredCode : SnakeCase(outcome.ToString());
        var metadata = new Dictionary<string, object?> { [CodeKey] = code, [FailureKey] = HasWait(outcome) ? failure : failure with { RetryAfter = null } };

        return AppError.Of(type, message ?? $"The source answered {outcome}.", metadata);
    }

    /// <summary>Creates the error of a malformed request.</summary>
    /// <param name="message">What is wrong with the request.</param>
    /// <returns>A <see cref="AppErrorType.Validation"/> error with the code <see cref="InvalidRequestCode"/>.</returns>
    public static AppError InvalidRequest(string message)
    {
        return AppError.Of(AppErrorType.Validation, message, new Dictionary<string, object?> { [CodeKey] = InvalidRequestCode });
    }

    /// <summary>Reads the error's code back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The code; <see langword="null"/> for an error it did not create.</returns>
    public static string? Code(AppError error)
    {
        return Read(error, CodeKey) as string;
    }

    /// <summary>Reads the typed failure back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The failure; <see langword="null"/> for a validation error or an error it did not create.</returns>
    public static SourceFailure? Failure(AppError error)
    {
        return Read(error, FailureKey) as SourceFailure;
    }

    /// <summary>Reads the fetch outcome back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The outcome; <see langword="null"/> for a validation error or an error it did not create.</returns>
    public static FetchOutcomeType? Outcome(AppError error)
    {
        return Failure(error)?.OutcomeType;
    }

    /// <summary>Reads the wait before asking again back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The wait; <see langword="null"/> when the read named none.</returns>
    public static TimeSpan? RetryAfter(AppError error)
    {
        return Failure(error)?.RetryAfter;
    }

    /// <summary>Tells whether an outcome keeps its wait: a refusal or a fetch timeout.</summary>
    private static bool HasWait(FetchOutcomeType outcome)
    {
        return outcome is FetchOutcomeType.Challenge or FetchOutcomeType.WaitingRoom
            or FetchOutcomeType.Blocked or FetchOutcomeType.RateLimited or FetchOutcomeType.LoginRequired or FetchOutcomeType.FetchTimeout;
    }

    private static object? Read(AppError error, string key)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Metadata is { } metadata && metadata.TryGetValue(key, out var value) ? value : null;
    }

    private static string SnakeCase(string name)
    {
        var text = new StringBuilder(name.Length + 4);
        foreach (char letter in name)
        {
            if (char.IsUpper(letter) && text.Length > 0)
                text.Append('_');
            text.Append(char.ToLowerInvariant(letter));
        }

        return text.ToString();
    }
}
