namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Represents where a fetch keeps the robots answers it reads.</summary>
/// <param name="ByOrigin">The answers, by origin.</param>
/// <param name="IsShared">Whether they are the host's own, which every public fetch reads.</param>
/// <param name="IsKept">Whether a later fetch finds them.</param>
internal readonly record struct RobotsAnswers(
    IDictionary<string, RobotsAnswer> ByOrigin,
    bool IsShared,
    bool IsKept);
