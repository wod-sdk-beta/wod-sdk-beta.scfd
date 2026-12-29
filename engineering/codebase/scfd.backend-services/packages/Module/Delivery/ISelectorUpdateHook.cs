using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Stores what follows a selector change, in the change's transaction, which holds the posts lock.</summary>
/// <param name="transaction">The change's transaction; the selector is stored in it.</param>
/// <param name="cancellationToken">The caller's token.</param>
internal delegate Task SelectorUpdateWrite(NpgsqlTransaction transaction, CancellationToken cancellationToken);

/// <summary>Reacts to a created or changed selector subscription: before, in and after the change.</summary>
internal interface ISelectorUpdateHook
{
    /// <summary>Reads before the posts lock, and returns what the change stores even when the host stops after it.</summary>
    /// <param name="connection">The connection the change is written on.</param>
    /// <param name="subscriptionId">The changed subscription, or null for a new one.</param>
    /// <param name="selector">The selector the change stores.</param>
    /// <param name="windowSinceUtc">The lower bound of the re-judged posts, or null for a new subscription.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>The write, which checks again what may have changed since; a failure of either fails the change.</returns>
    Task<SelectorUpdateWrite> OnPreparingAsync(NpgsqlConnection connection, Guid? subscriptionId, SubscriptionSelector selector,
        DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken);

    /// <summary>Runs after a selector subscription was created or its selector changed.</summary>
    /// <param name="subscriptionId">The selector subscription.</param>
    /// <param name="windowSinceUtc">The lower bound of the re-judged posts, or null for a new subscription.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <remarks>A failure here is logged and never fails the change.</remarks>
    Task OnUpdatedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken);
}
