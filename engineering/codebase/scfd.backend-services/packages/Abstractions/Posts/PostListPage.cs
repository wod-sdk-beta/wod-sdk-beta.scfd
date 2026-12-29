namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Represents how many canonical posts a list reads.</summary>
/// <param name="Limit">The most posts to return.</param>
internal sealed record PostListPage(int Limit)
{
    /// <summary>Holds the most posts one list returns.</summary>
    internal const int MaxLimit = 500;
}
