namespace WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

/// <summary>Classifies a response as a challenge, a block, a rate limit or a gate, not a parse failure.</summary>
/// <remarks>It only classifies; nothing solves or routes around what it finds.</remarks>
public interface IChallengeDetector
{
    /// <summary>Gets the detector's stable key, recorded with each verdict.</summary>
    string Key { get; }

    /// <summary>Reads a response for a challenge, a block, a rate limit or a gate.</summary>
    /// <param name="probe">The response's status, headers and the start of its body.</param>
    /// <returns>The verdict, or null when the response is content.</returns>
    ChallengeVerdict? Detect(ChallengeProbe probe);
}
