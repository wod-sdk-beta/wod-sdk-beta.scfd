using System.Diagnostics;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Counts the commands and batches the code under test sends to PostgreSQL while it is open.</summary>
/// <remarks>It counts only what runs below its own activity, so tests running beside it add nothing.</remarks>
internal sealed class RoundTripCounter : IDisposable
{
    private readonly Activity root = new Activity(nameof(RoundTripCounter)).Start();
    private readonly ActivityListener listener;
    private int count;

    internal RoundTripCounter()
    {
        listener = new ActivityListener
        {
            ShouldListenTo = static source => source.Name == "Npgsql",
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.PropagationData,
            ActivityStarted = activity => { if (activity.TraceId == root.TraceId) Interlocked.Increment(ref count); },
        };
        ActivitySource.AddActivityListener(listener);
    }

    /// <summary>Gets the round trips so far.</summary>
    internal int Count => Volatile.Read(ref count);

    /// <inheritdoc />
    public void Dispose()
    {
        listener.Dispose();
        root.Dispose();
    }
}
