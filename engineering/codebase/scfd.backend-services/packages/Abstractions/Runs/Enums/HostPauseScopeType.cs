namespace WoD.Sdk.Beta.Be.Scfd.Runs.Enums;

/// <summary>Refers to what holds a host lane's work back: the whole host's pause or the lane's own.</summary>
public enum HostPauseScopeType
{
    /// <summary>Refers to the pause or Retry-After of the whole host, which its lanes share.</summary>
    Host,

    /// <summary>Refers to the pause of the one lane.</summary>
    Lane,
}
