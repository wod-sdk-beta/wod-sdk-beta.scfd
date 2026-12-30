using Microsoft.Extensions.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Extends the logging of the event match advice.</summary>
internal static partial class SubjectLogExtensions
{
    /// <summary>Logs the candidates the event lookup found for a post.</summary>
    /// <param name="logger">The caller's logger.</param>
    /// <param name="candidateCount">The candidates found.</param>
    /// <param name="postId">The post.</param>
    [LoggerMessage(EventId = 1607, Level = LogLevel.Debug, Message = "Event lookup found {CandidateCount} candidates for post {PostId}")]
    public static partial void EventCandidatesFound(
        this ILogger logger,
        int candidateCount,
        Guid postId);

    /// <summary>Logs advice that threw; the resolver goes on without it.</summary>
    /// <param name="logger">The caller's logger.</param>
    /// <param name="postId">The post.</param>
    /// <param name="exceptionType">The exception's type name.</param>
    [LoggerMessage(EventId = 1608, Level = LogLevel.Warning, Message = "Event matching advice failed for post {PostId} ({ExceptionType})")]
    public static partial void EventAdviceFailed(
        this ILogger logger,
        Guid postId,
        string exceptionType);
}
