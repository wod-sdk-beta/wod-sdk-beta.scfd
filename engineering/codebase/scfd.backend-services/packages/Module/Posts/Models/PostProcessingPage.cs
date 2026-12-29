namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;

/// <summary>Represents how many processing results a caller asks a post for.</summary>
/// <param name="Limit">The most results to return.</param>
internal sealed record PostProcessingPage(int Limit)
{
    /// <summary>Holds the most results one read returns.</summary>
    internal const int MaxLimit = 100;
}
