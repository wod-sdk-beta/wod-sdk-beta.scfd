namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the run change feed's reconnect and buffer defaults.</summary>
public sealed class ScfdRunChangeFeedOptions
{
    /// <summary>Gets or sets the wait before the listener reconnects after its connection fails.</summary>
    public TimeSpan ReconnectDelay { get; set; } = TimeSpan.FromSeconds(2);
    /// <summary>Gets or sets the changes each subscriber buffers before the oldest is dropped.</summary>
    public int SubscriberCapacity { get; set; } = 256;
}
