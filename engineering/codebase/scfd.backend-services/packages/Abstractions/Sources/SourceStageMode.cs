namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Refers to what starts a stage's runs.</summary>
public enum SourceStageMode
{
    /// <summary>An enabled, automatic schedule of the stage drives it.</summary>
    Scheduled,

    /// <summary>Only a person starts it.</summary>
    OnDemand,
}
