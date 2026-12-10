namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Reacts to a created or changed selector subscription, after the change committed.</summary>
/// <remarks>A hook's failure is logged and never fails the write; a retry is the hook's own state.</remarks>
internal interface ISelectorUpdateHook
{
    /// <summary>Runs after a selector subscription was created or its selector changed.</summary>
    /// <param name="subscriptionId">The selector subscription.</param>
    /// <param name="windowSinceUtc">The lower bound of the re-judged posts, or null for a new subscription.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    Task OnUpdatedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken);
}
