namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the run change feed's reconnect, liveness and buffer defaults.</summary>
public sealed class ScfdRunChangeFeedOptions
{
    /// <summary>Gets or sets the wait before the listener reconnects after its connection fails.</summary>
    public TimeSpan ReconnectDelay { get; set; } = TimeSpan.FromSeconds(2);
    /// <summary>Gets or sets how long an idle listener waits before it checks that its connection is alive.</summary>
    public TimeSpan PingInterval { get; set; } = TimeSpan.FromSeconds(30);
    /// <summary>Gets or sets the changes each subscriber buffers; past it the oldest is dropped and the subscriber is told to read everything again.</summary>
    public int SubscriberCapacity { get; set; } = 256;
}
