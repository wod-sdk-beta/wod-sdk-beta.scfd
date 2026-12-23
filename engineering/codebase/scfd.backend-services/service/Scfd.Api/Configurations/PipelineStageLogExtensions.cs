namespace Scfd.Api.Configurations;

/// <summary>Extends the logging of the pipeline stage seed.</summary>
internal static partial class PipelineStageLogExtensions
{
    /// <summary>Logs a configured entry that names no one registered source section.</summary>
    /// <param name="logger">The host's logger.</param>
    [LoggerMessage(EventId = 4004, Level = LogLevel.Warning, Message = "No unique registered source section matches a Scfd:PipelineStages entry")]
    public static partial void StageEntryUnmatched(this ILogger logger);

    /// <summary>Logs a configured entry that names a source the host did not load.</summary>
    /// <param name="logger">The host's logger.</param>
    [LoggerMessage(EventId = 4005, Level = LogLevel.Warning, Message = "A Scfd:PipelineStages entry names a source this host has not loaded")]
    public static partial void StageSourceNotLoaded(this ILogger logger);
}
