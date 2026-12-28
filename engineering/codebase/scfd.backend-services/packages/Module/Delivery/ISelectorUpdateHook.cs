using Npgsql;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Reacts to a created or changed selector subscription, in the change's transaction and after it.</summary>
internal interface ISelectorUpdateHook
{
    /// <summary>Stores, with the change, what must follow it even when the host stops right after the commit.</summary>
    /// <param name="connection">The connection the change is written on.</param>
    /// <param name="transaction">The change's transaction, which holds the posts lock and the stored selector.</param>
    /// <param name="windowSinceUtc">The lower bound of the re-judged posts, or null for a new subscription.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <remarks>A failure here fails the change.</remarks>
    Task OnUpdatingAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken);

    /// <summary>Runs after a selector subscription was created or its selector changed.</summary>
    /// <param name="subscriptionId">The selector subscription.</param>
    /// <param name="windowSinceUtc">The lower bound of the re-judged posts, or null for a new subscription.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <remarks>A failure here is logged and never fails the change.</remarks>
    Task OnUpdatedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken);
}
