using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Asks each detector in turn and returns the first verdict: the generic detector, then the detectors a registry
/// library added with <c>AddChallengeDetector</c>, in the order added.</summary>
internal sealed class ChallengeDetectorChain(IReadOnlyList<IChallengeDetector> detectors) : IChallengeDetector
{
    /// <inheritdoc />
    public string Key => "chain";

    /// <inheritdoc />
    public ChallengeVerdict? Detect(ChallengeProbe probe)
    {
        ArgumentNullException.ThrowIfNull(probe);

        foreach (IChallengeDetector detector in detectors)
            if (detector.Detect(probe) is { } verdict)
                return verdict;

        return null;
    }
}
