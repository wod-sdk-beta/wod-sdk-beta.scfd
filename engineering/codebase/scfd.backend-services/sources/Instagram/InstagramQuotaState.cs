namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Holds whether the last quota reading was over the pause threshold, for the host's one connection.</summary>
internal sealed class InstagramQuotaState
{
    private int _isOver;

    /// <summary>Records a reading's side of the threshold; true when it differs from the last one's.</summary>
    internal bool TryCross(bool isOver)
    {
        return Interlocked.Exchange(ref _isOver, isOver ? 1 : 0) != (isOver ? 1 : 0);
    }
}
