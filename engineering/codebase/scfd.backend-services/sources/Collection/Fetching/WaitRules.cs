namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds which of two moments or waits binds a host: always the later, always the longer.</summary>
internal static class WaitRules
{
    internal static DateTimeOffset? Later(DateTimeOffset? left, DateTimeOffset? right)
    {
        return left is null ? right : right is null || left >= right ? left : right;
    }

    internal static DateTimeOffset Later(DateTimeOffset left, DateTimeOffset right)
    {
        return left >= right ? left : right;
    }

    internal static TimeSpan Longer(TimeSpan left, TimeSpan right)
    {
        return left >= right ? left : right;
    }
}
