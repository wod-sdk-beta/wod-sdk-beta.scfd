namespace Scfd.Tests.Conformance.Skipping;

/// <summary>Raised by a case that must seed sources on a running image; the framework reports it as skipped.</summary>
/// <remarks>No route seeds a source into a running image, so a case that declares one cannot run there yet.</remarks>
public sealed class ImageRunSkipException() : Exception(Reason)
{
    /// <summary>Holds the reason the skipped case reports.</summary>
    public const string Reason = "sources are declared in code; seeding a running image waits on the startup registry-sync design";
}
