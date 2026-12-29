namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents how much of a source's newest posts a caller asks for.</summary>
/// <param name="Limit">The most posts.</param>
internal sealed record ContentSourcePostListPage(int Limit);
