namespace WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Refers to how a Post Preview Capture stage walks its section's catalog on each run.</summary>
public enum DiscoveryWalkType
{
    /// <summary>Resume at the last run's catalog cursor; a finished cycle restarts at page one. The default.</summary>
    Resume,

    /// <summary>Clear the cursor and read every catalog page, whatever the request budget.</summary>
    Full,

    /// <summary>Clear the cursor and read from the first page until a page saves no new discovery.</summary>
    New,
}
