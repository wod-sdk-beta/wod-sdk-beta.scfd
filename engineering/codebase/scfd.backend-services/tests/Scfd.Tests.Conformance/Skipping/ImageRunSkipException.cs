namespace Scfd.Tests.Conformance.Skipping;

/// <summary>Raised by a case that must seed sources while the suite runs against a running image; the test framework reports the case as skipped.</summary>
/// <remarks>A running image declares its sources in code, and no route seeds one, so a case that declares a source through
/// <c>IPostSourceDeclarer</c> cannot run there until the startup registry sync is designed.</remarks>
public sealed class ImageRunSkipException() : Exception(Reason)
{
    /// <summary>Holds the reason the skipped case reports.</summary>
    public const string Reason = "sources are declared in code; seeding a running image waits on the startup registry-sync design";
}
