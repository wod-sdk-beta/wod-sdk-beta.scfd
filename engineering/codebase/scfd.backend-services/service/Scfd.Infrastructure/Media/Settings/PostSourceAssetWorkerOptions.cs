namespace Scfd.Infrastructure.Media.Settings;

/// <summary>Holds the waits and the deadline that pace the source asset worker's scans and copy attempts.</summary>
/// <remarks>Every member is a duration greater than zero; the registration rejects a value that is not.</remarks>
internal sealed class PostSourceAssetWorkerOptions
{
    /// <summary>Gets or sets how often the worker queues the assets the media rules newly cover; default one minute.</summary>
    public TimeSpan ScanInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Gets or sets how long the worker waits when no asset is ready to copy; default five seconds.</summary>
    public TimeSpan IdleDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets or sets how long the worker waits after an unexpected failure before it tries again; default fifteen seconds.</summary>
    public TimeSpan FailureDelay { get; set; } = TimeSpan.FromSeconds(15);

    /// <summary>Gets or sets the time one copy attempt, fetch and upload together, may take; default two minutes.</summary>
    public TimeSpan CopyDeadline { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>Gets or sets how long an asset waits before a retry when its URL fails the destination policy; default seven days.</summary>
    public TimeSpan RejectedWait { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Gets or sets how long an asset waits before a retry when the fetch ended without an image to copy
    /// (<c>Ok</c>, <c>Gone</c> or <c>RobotsDisallowed</c>); default one day.</summary>
    public TimeSpan RefusedWait { get; set; } = TimeSpan.FromDays(1);

    /// <summary>Gets or sets how long an asset waits before a retry when the fetch failed and named no retry time; default one hour.</summary>
    public TimeSpan FetchRetryWait { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Gets or sets how long an asset waits before a retry when Files declined the upload; default fifteen minutes.</summary>
    public TimeSpan FilesDeclinedWait { get; set; } = TimeSpan.FromMinutes(15);
}
