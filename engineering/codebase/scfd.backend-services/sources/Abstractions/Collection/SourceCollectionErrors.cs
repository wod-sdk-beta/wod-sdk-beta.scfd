using System.Text;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Turns a refused or failed read into the kernel's <see cref="AppError"/>, with the fetch outcome as its code.</summary>
/// <remarks>
/// <list type="bullet">
/// <item><see cref="FetchOutcome.Gone"/> is <see cref="AppErrorType.NotFound"/>.</item>
/// <item><see cref="FetchOutcome.RobotsDisallowed"/>, <see cref="FetchOutcome.Restricted"/> and <see cref="FetchOutcome.NotApproved"/>
/// are <see cref="AppErrorType.Forbidden"/>.</item>
/// <item>A challenge, waiting room, block, rate limit or login wall is <see cref="AppErrorType.ExternalUnavailable"/>; only
/// these keep the host's wait.</item>
/// <item><see cref="FetchOutcome.RenderRequired"/> and <see cref="FetchOutcome.CapabilityUnavailable"/> are
/// <see cref="AppErrorType.ExternalUnavailable"/> with the code <see cref="RenderRequiredCode"/>.</item>
/// <item>Every other outcome is <see cref="AppErrorType.ExternalUnavailable"/>; a malformed request is
/// <see cref="AppErrorType.Validation"/> with the code <see cref="InvalidRequestCode"/>.</item>
/// <item>A refused or failed read carries a <see cref="SourceFailure"/> under <see cref="FailureKey"/>; a malformed request
/// carries none.</item>
/// </list>
/// </remarks>
public static class SourceCollectionErrors
{
    /// <summary>The metadata key of the error's code: the snake-case fetch outcome, <see cref="RenderRequiredCode"/> or
    /// <see cref="InvalidRequestCode"/>.</summary>
    public const string CodeKey = "code";

    /// <summary>The metadata key of the read's typed <see cref="SourceFailure"/>.</summary>
    public const string FailureKey = "failure";

    /// <summary>The code of a page that shows its content only through JavaScript, or of a missing renderer.</summary>
    public const string RenderRequiredCode = "render_required";

    /// <summary>The code of a malformed request.</summary>
    public const string InvalidRequestCode = "invalid_request";

    /// <summary>Creates the error a refused or failed read maps to.</summary>
    /// <param name="outcome">The read's outcome; never <see cref="FetchOutcome.Ok"/>.</param>
    /// <param name="retryAfter">The host's wait, when it named one.</param>
    /// <param name="message">The read's message; a default names the outcome.</param>
    /// <param name="challenge">The challenge kind, when the host answered one.</param>
    /// <param name="evidence">What the read saw; empty by default.</param>
    /// <returns>The error, with its code and <see cref="SourceFailure"/> in <see cref="AppError.Metadata"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="outcome"/> is <see cref="FetchOutcome.Ok"/> or undefined.</exception>
    public static AppError FromOutcome(FetchOutcome outcome, TimeSpan? retryAfter = null, string? message = null,
        ChallengeKind? challenge = null, SourceFailureEvidence? evidence = null)
    {
        if (outcome == FetchOutcome.Ok)
            throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "A successful read is not an error.");

        var type = outcome switch
        {
            FetchOutcome.Gone => AppErrorType.NotFound,
            FetchOutcome.RobotsDisallowed or FetchOutcome.Restricted or FetchOutcome.NotApproved => AppErrorType.Forbidden,
            _ => AppErrorType.ExternalUnavailable,
        };
        var code = outcome is FetchOutcome.RenderRequired or FetchOutcome.CapabilityUnavailable ? RenderRequiredCode : SnakeCase(outcome.ToString());
        var failure = new SourceFailure
        {
            Outcome = outcome, Challenge = challenge, RetryAfter = IsRefusal(outcome) ? retryAfter : null,
            Evidence = evidence ?? new(),
        };
        var metadata = new Dictionary<string, object?> { [CodeKey] = code, [FailureKey] = failure };

        return AppError.Of(type, message ?? $"The source answered {outcome}.", metadata);
    }

    /// <summary>Creates the error of a malformed request: neither or both of two exclusive fields, a category of another
    /// registry, a deal the category does not have.</summary>
    /// <param name="message">What is wrong with the request.</param>
    /// <returns>A <see cref="AppErrorType.Validation"/> error with the code <see cref="InvalidRequestCode"/>.</returns>
    public static AppError InvalidRequest(string message) =>
        AppError.Of(AppErrorType.Validation, message, new Dictionary<string, object?> { [CodeKey] = InvalidRequestCode });

    /// <summary>Reads the error's code back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The code; <see langword="null"/> for an error it did not create.</returns>
    public static string? Code(AppError error) => Read(error, CodeKey) as string;

    /// <summary>Reads the typed failure back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The failure; <see langword="null"/> for a validation error or an error it did not create.</returns>
    public static SourceFailure? Failure(AppError error) => Read(error, FailureKey) as SourceFailure;

    /// <summary>Reads the fetch outcome back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The outcome; <see langword="null"/> for a validation error or an error it did not create.</returns>
    public static FetchOutcome? Outcome(AppError error) => Failure(error)?.Outcome;

    /// <summary>Reads the host's wait back.</summary>
    /// <param name="error">An error this class created.</param>
    /// <returns>The wait; <see langword="null"/> when the host named none.</returns>
    public static TimeSpan? RetryAfter(AppError error) => Failure(error)?.RetryAfter;

    private static bool IsRefusal(FetchOutcome outcome) => outcome is FetchOutcome.Challenge or FetchOutcome.WaitingRoom
        or FetchOutcome.Blocked or FetchOutcome.RateLimited or FetchOutcome.LoginRequired;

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
