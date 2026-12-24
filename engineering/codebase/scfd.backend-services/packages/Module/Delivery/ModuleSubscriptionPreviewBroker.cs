using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Counts what a selector would deliver over the pool's live and suspect posts, before it is saved.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed class ModuleSubscriptionPreviewBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IUtcClock clock) : ISubscriptionPreviewBroker
{
    /// <inheritdoc />
    public async Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default)
    {
        if (SubscriptionPreviewRules.Read(request, clock.UtcNow, out var selector, out var since) is { } problem) return Invalid(problem);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        if (!await PostgresSubscriptionRepository.IsTenantActiveAsync(connection, transaction, request.TenantId, cancellationToken))
            return Missing("Active tenant not found.");
        if (await PostgresSubscriptionPreviewReadRepository.ValidateStoreAsync(connection, transaction, selector, cancellationToken) is { } refusal)
            return Invalid(refusal);

        var sources = await PostgresSubscriptionPreviewReadRepository.ReadContentSourcesAsync(connection, transaction, cancellationToken);
        var (read, isTruncated) = await PostgresSubscriptionPreviewReadRepository.ReadPostsAsync(connection, transaction, since,
            SubscriptionPreviewRules.MaxPosts, cancellationToken);
        var links = await PostgresSubscriptionPreviewReadRepository.ReadLinksAsync(connection, transaction, read, sources, cancellationToken);
        var sections = await PostgresSelectorRepository.ReadSectionsAsync(connection, transaction, [selector], links.Values.SelectMany(list => list).Select(link => link.LinkId), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        PreviewCandidate[] candidates = [.. read.Select(post => new PreviewCandidate(post.Id, post.Revision, post.Title, post.TitleEn, post.LastUpdatedAtUtc,
            new SelectorPostFacts { Envelope = post.Envelope, Links = links.GetValueOrDefault(post.Id) ?? [], PrimaryLinkId = post.PrimaryLinkId }))];

        return Result<SubscriptionPreviewModel>.Ok(SubscriptionPreviewRules.Judge(selector, request, since, candidates, isTruncated, sections, sources));
    }

    private static Result<SubscriptionPreviewModel> Invalid(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.Validation(message));
    private static Result<SubscriptionPreviewModel> Missing(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.NotFound(message));
}
