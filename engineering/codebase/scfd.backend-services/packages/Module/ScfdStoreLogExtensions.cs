using Microsoft.Extensions.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Module;

/// <summary>Extends the logging of the store's boot.</summary>
internal static partial class ScfdStoreLogExtensions
{
    /// <summary>Logs partitions the boot could not create while this month's exists; the daily upkeep tries again.</summary>
    /// <param name="logger">The partition upkeep's logger.</param>
    /// <param name="exceptionType">The exception's type name.</param>
    [LoggerMessage(EventId = 1307, Level = LogLevel.Error,
        Message = "Capture partition creation failed at boot ({ExceptionType}); the daily upkeep tries again")]
    public static partial void PartitionCreationFailed(this ILogger logger, string exceptionType);
}
