using Microsoft.Extensions.Logging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Extends the logging of background workers that stay off on a host.</summary>
internal static partial class WorkerLogExtensions
{
    /// <summary>Holds the setting that switches the engine's workers off.</summary>
    public const string EngineSettingKey = "Scfd:Worker:Enabled";

    /// <summary>Logs a worker that a setting keeps off, once at startup.</summary>
    /// <param name="logger">The worker's logger.</param>
    /// <param name="workerType">The worker's type name.</param>
    /// <param name="settingKey">The setting that reads false.</param>
    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "{WorkerType} is off: {SettingKey} is false on this host")]
    public static partial void WorkerSwitchedOff(
        this ILogger logger,
        string workerType,
        string settingKey);

    /// <summary>Logs a worker that stays off because the host does not compose a service it needs.</summary>
    /// <param name="logger">The worker's logger.</param>
    /// <param name="workerType">The worker's type name.</param>
    /// <param name="dependencyType">The type name of the missing service.</param>
    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "{WorkerType} is off: the host composes no {DependencyType}")]
    public static partial void WorkerDependencyMissed(
        this ILogger logger,
        string workerType,
        string dependencyType);
}
