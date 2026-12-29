using System.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Counts what a selector would deliver over the pool's live and suspect posts, before it is saved.</summary>
/// <remarks>Described in <c>engineering/development/subscription-selectors.md</c>.</remarks>
internal sealed class ModuleSubscriptionPreviewBroker(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IUtcClock clock,
    IValidator<SubscriptionPreviewRequest> previewValidator) : ISubscriptionPreviewBroker
{
    /// <inheritdoc />
    public async Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null) return Result<SubscriptionPreviewModel>.Fail(SubscriptionErrors.PreviewSelectorRequired());
        if (previewValidator.Check(request) is { } invalid) return Result<SubscriptionPreviewModel>.Fail(invalid);

        var (selector, since) = SubscriptionPreviewRules.Read(request, clock.UtcNow);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);

        if (!await PostgresSubscriptionRepository.IsTenantActiveAsync(connection, transaction, request.TenantId, cancellationToken))
            return Result<SubscriptionPreviewModel>.Fail(SubscriptionErrors.TenantInactive());
        if (await PostgresSelectorRepository.FindUnknownReferenceAsync(connection, transaction, selector, cancellationToken) is { } unknown)
            return Result<SubscriptionPreviewModel>.Fail(unknown);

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
}
