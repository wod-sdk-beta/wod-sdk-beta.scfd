using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>Represents one section of a source as setup leaves it, on a fresh host over a fake origin.</summary>
/// <param name="host">The host.</param>
/// <param name="origin">The origin the host fetches from.</param>
/// <param name="pipelineId">The section's pipeline.</param>
/// <param name="subscriptionId">The subscription setup made to the section.</param>
internal abstract class CollectedSection(
    SetupHost host,
    FakeOrigin origin,
    Guid pipelineId,
    Guid subscriptionId) : IAsyncDisposable
{
    /// <summary>Holds the interval of the preview stage, which reads the listing.</summary>
    internal static readonly TimeSpan PreviewEvery = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan FollowUpEvery = TimeSpan.FromMinutes(1);

    /// <summary>Gets the host.</summary>
    internal SetupHost Host { get; } = host;

    /// <summary>Gets the origin the host fetches from.</summary>
    internal FakeOrigin Origin { get; } = origin;

    /// <summary>Gets the section's pipeline, its schedules off.</summary>
    internal Guid PipelineId { get; } = pipelineId;

    /// <summary>Gets the subscription setup made to the section.</summary>
    internal Guid SubscriptionId { get; } = subscriptionId;

    /// <summary>Gets the URL of the section's listing.</summary>
    internal abstract string Listing { get; }

    /// <summary>Gets another section of the source on the same host, which the same setup subscribed.</summary>
    internal abstract CollectedSection Neighbour { get; }

    /// <summary>Serves the section's listing with one readable item, the same at every call.</summary>
    /// <returns>The item's link.</returns>
    internal abstract string ServeItem();

    /// <summary>Turns the preview and follow-up schedules on and queues the preview that is then due.</summary>
    internal async Task QueuePreviewAsync()
    {
        await Host.EnableStageAsync(PipelineId, WorkType.PostPreviewCapture, PreviewEvery);
        await Host.EnableStageAsync(PipelineId, WorkType.PostFollowUpCapture, FollowUpEvery);
        (await Host.TickAsync()).Should().Be(1, "the preview is due and the follow-up has nothing to read");
    }

    /// <summary>Queues the first preview and works it off.</summary>
    internal async Task RunPreviewAsync()
    {
        await QueuePreviewAsync();
        await Host.DrainAsync();
    }

    /// <summary>Moves to the follow-up's next slot and queues it, without working it.</summary>
    internal async Task QueueFollowUpAsync()
    {
        Host.Clock.Advance(FollowUpEvery);
        (await Host.TickAsync()).Should().Be(1, "the listed items are due");
    }

    /// <summary>Saves an item limit with the capture schedule on, as an operator updates a pipeline.</summary>
    /// <param name="maxItems">The limit.</param>
    internal async Task SaveCaptureAsync(int maxItems)
    {
        var pipeline = await Host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.GetPipelineAsync(PipelineId));
        var update = new PipelineUpdate
        {
            Name = pipeline.Name, Scope = pipeline.Scope, Limits = new() { MaxItems = maxItems },
            Schedules =
            [
                .. pipeline.Schedules.Select(row => new ScheduleDeclaration
                {
                    Type = row.Type, ModeType = row.ModeType, Every = row.Every, Cron = row.Cron, TimeZone = row.TimeZone,
                    IsEnabled = row.Type == WorkType.Capture,
                }),
            ],
        };
        await Host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.UpdatePipelineAsync(pipeline.Id, update));
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return Host.DisposeAsync();
    }
}
