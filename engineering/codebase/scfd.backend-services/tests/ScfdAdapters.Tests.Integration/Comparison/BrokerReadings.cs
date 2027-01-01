namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Reads a recorded section once with each broker, through its scheduled preview and follow-up.</summary>
public abstract class BrokerReadings : IAsyncLifetime
{
    /// <summary>Gets what the engine's broker left.</summary>
    internal SectionReadings Engine { get; private set; } = null!;

    /// <summary>Gets what the typed broker left.</summary>
    internal SectionReadings Typed { get; private set; } = null!;

    /// <summary>Gets the source and its two brokers.</summary>
    private protected abstract BrokerPair Pair { get; }

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        (Engine, Typed) = await ComparedSection.PlayAsync(Pair, CreateOrigin, async section =>
        {
            await section.CollectAsync();

            return await section.ReadAsync();
        });
    }

    /// <inheritdoc />
    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    /// <summary>Builds an origin that serves the section.</summary>
    private protected abstract RecordedOrigin CreateOrigin();
}

/// <summary>Reads the recorded OLX section with each broker.</summary>
public sealed class OlxReadings : BrokerReadings
{
    private protected override BrokerPair Pair => BrokerPair.Olx;

    private protected override RecordedOrigin CreateOrigin()
    {
        return OlxPages.Origin();
    }
}

/// <summary>Reads the recorded Afisha section with each broker.</summary>
public sealed class AfishaReadings : BrokerReadings
{
    private protected override BrokerPair Pair => BrokerPair.Afisha;

    private protected override RecordedOrigin CreateOrigin()
    {
        return AfishaPages.Origin();
    }
}
