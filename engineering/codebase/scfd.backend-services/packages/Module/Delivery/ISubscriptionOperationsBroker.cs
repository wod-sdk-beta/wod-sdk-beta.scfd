using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Operates a selector subscription's cutover: diff against a filter, explain one post, adopt posts.</summary>
/// <remarks>The module's own surface for the <c>subscriptions</c> verb; not an HTTP contract.</remarks>
public interface ISubscriptionOperationsBroker
{
    /// <summary>Compares the selector's verdicts with a filter's over recent posts; writes nothing.</summary>
    /// <remarks>Takes a registered or tag filter key; the start defaults to seven days back.</remarks>
    /// <param name="request">The subscription, filter, window and detail to list.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The counts and disagreements; a validation failure, or not found for a missing subscription.</returns>
    Task<Result<SelectorDiffModel>> DiffAsync(SelectorDiffRequest request, CancellationToken cancellationToken = default);

    /// <summary>Judges one post's current revision and says what the log holds of it; writes nothing.</summary>
    /// <param name="subscriptionId">The selector subscription.</param>
    /// <param name="postId">A post of the subscription's container.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The verdict, clauses and context; not found for a missing subscription or post.</returns>
    Task<Result<SelectorExplainModel>> ExplainAsync(Guid subscriptionId, Guid postId, CancellationToken cancellationToken = default);

    /// <summary>Writes the posts other subscriptions hold into a selector subscription's log.</summary>
    /// <remarks>Supply source subscriptions distinct from the adopter.</remarks>
    /// <param name="request">The adopter, the subscriptions to adopt from and whether it is a dry run.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>What was considered and written; invalid, a conflict when inactive, or not found.</returns>
    Task<Result<SelectorAdoptModel>> AdoptAsync(SelectorAdoptRequest request, CancellationToken cancellationToken = default);
}
