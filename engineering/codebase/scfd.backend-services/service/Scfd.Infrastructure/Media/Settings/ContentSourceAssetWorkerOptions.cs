namespace Scfd.Infrastructure.Media.Settings;

/// <summary>Holds the waits and the deadline that pace the source asset worker's scans and copy attempts.</summary>
internal sealed class ContentSourceAssetWorkerOptions
{
    /// <summary>Gets or sets how often the worker queues newly covered assets; default one minute.</summary>
    public TimeSpan ScanInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Gets or sets how long the worker waits when no asset is ready to copy; default five seconds.</summary>
    public TimeSpan IdleDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets or sets the wait after an unexpected failure; default fifteen seconds.</summary>
    public TimeSpan FailureDelay { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Gets or sets the time one copy attempt, fetch and upload, may take; default two minutes.</summary>
    public TimeSpan CopyDeadline { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Gets or sets the retry wait when the URL fails the destination policy; default seven days.</summary>
    public TimeSpan RejectedWait { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Gets or sets the retry wait when the fetch ended with no image to copy; default one day.</summary>
    public TimeSpan RefusedWait { get; set; } = TimeSpan.FromDays(1);

    /// <summary>Gets or sets the retry wait when the fetch failed with no retry time; default one hour.</summary>
    public TimeSpan FetchRetryWait { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Gets or sets the retry wait when Files declined the upload; default fifteen minutes.</summary>
    public TimeSpan FilesDeclinedWait { get; set; } = TimeSpan.FromMinutes(15);
}
