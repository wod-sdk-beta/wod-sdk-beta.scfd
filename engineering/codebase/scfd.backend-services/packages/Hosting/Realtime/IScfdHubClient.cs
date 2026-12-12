namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;

/// <summary>Defines the hints a console receives on the SCFD hub; each says to read the REST state again.</summary>
public interface IScfdHubClient
{
    /// <summary>Receives a run's ids and status after a write; the counters are read over REST.</summary>
    /// <param name="message">The run that changed.</param>
    Task RunChanged(RunChangedMessage message);

    /// <summary>Receives the order to read every run again, since changes may have been missed.</summary>
    Task RunsResync();
}
