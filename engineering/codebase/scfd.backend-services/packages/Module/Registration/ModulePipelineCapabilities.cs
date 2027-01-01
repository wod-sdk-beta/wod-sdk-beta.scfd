using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Answers a pipeline's rules from the host's capture processors and its scheduler.</summary>
/// <param name="hasProcessor">Whether a capture processor is registered under a key.</param>
/// <param name="now">The time the first slot is searched from.</param>
internal sealed class ModulePipelineCapabilities(Func<string, bool> hasProcessor, Func<DateTimeOffset> now) : IPipelineCapabilities
{
    /// <summary>Creates the capabilities of a composed host.</summary>
    /// <param name="services">The host's keyed services.</param>
    /// <param name="clock">The clock.</param>
    [ActivatorUtilitiesConstructor]
    public ModulePipelineCapabilities(IServiceProviderIsKeyedService services, IUtcClock clock)
        : this(key => CaptureProcessors.IsRegistered(services, key), () => clock.UtcNow)
    {
    }

    /// <inheritdoc />
    public bool HasProcessor(string key)
    {
        return hasProcessor(key);
    }

    /// <inheritdoc />
    public bool HasSlot(ScheduleDeclaration schedule)
    {
        // A disabled row is checked as if enabled, so enabling it later cannot leave it with no slot.
        var model = new ScheduleModel
        {
            Id = Guid.Empty, Type = schedule.Type, ModeType = schedule.ModeType, Every = schedule.Every, MaxEvery = schedule.MaxEvery,
            Cron = schedule.Cron, TimeZone = schedule.TimeZone, Window = schedule.Window, IsEnabled = true, Stage = schedule.Stage,
        };

        return ScheduleCalculator.Next(model, now(), first: true) is not null;
    }
}
