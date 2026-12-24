using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;

/// <summary>Counts what a selector would deliver over a <see cref="FakePostBroker"/>'s live and suspect posts.</summary>
public sealed class FakeSubscriptionPreviewBroker : ISubscriptionPreviewBroker
{
    private const string PostTagsExtras = "postTags";

    private readonly FakePostBroker posts;
    private readonly IRegistrationBroker registry;
    private readonly IUtcClock clock;
    private readonly FakeLinkFinders finders;

    /// <summary>Creates a fake over the same registry and post store used by the consumer's other tests.</summary>
    public FakeSubscriptionPreviewBroker(FakePostBroker posts, IRegistrationBroker registry, IUtcClock clock)
    {
        this.posts = posts; this.registry = registry; this.clock = clock;
        finders = new FakeLinkFinders(posts);
        posts.Captured += (_, _, _, foundBy, runId, linkId) => finders.Record(linkId!.Value, runId, foundBy);
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (SubscriptionPreviewRules.Read(request, clock.UtcNow, out var selector, out var since) is { } problem) return Invalid(problem);

        if (await registry.GetTenantAsync(request.TenantId, cancellationToken) is not Result<TenantModel>.Success { Value.Status: TenantStatus.Active })
            return Missing("Active tenant not found.");
        if (await FakeDeliveryBroker.RefsProblemAsync(registry, selector, cancellationToken) is { } refusal) return Invalid(refusal);

        var sources = await registry.ListContentSourcesAsync(cancellationToken) is Result<IReadOnlyList<ContentSourceModel>>.Success { Value: var listed }
            ? listed.ToDictionary(source => source.Id, source => new PreviewContentSource(source.Name, source.ContentPublisherId)) : [];
        List<PostModel> window;
        (IReadOnlyDictionary<Guid, Guid> ContentPublishers, IReadOnlyDictionary<Guid, SelectorSection> Sections) scope;

        lock (posts.Gate)
        {
            window = [.. posts.Snapshot().Where(post => post.MergedInto is null && post.Status != PostStatus.Gone && post.LastUpdatedAtUtc >= since)
                .OrderByDescending(post => post.LastUpdatedAtUtc).ThenByDescending(post => post.Id).Take(SubscriptionPreviewRules.MaxPosts + 1)];
            scope = FakeDeliveryBroker.ReadScope(registry, finders, [selector], window);
        }

        bool truncated = window.Count > SubscriptionPreviewRules.MaxPosts;
        if (truncated) window.RemoveAt(window.Count - 1);

        PreviewCandidate[] candidates = [.. window.Select(post => new PreviewCandidate(post.Id, post.Revision, post.Base.Title, TitleEn(post.Base),
            post.LastUpdatedAtUtc, FakeDeliveryBroker.Facts(post, scope.ContentPublishers)))];

        return Result<SubscriptionPreviewModel>.Ok(SubscriptionPreviewRules.Judge(selector, request, since, candidates, truncated, scope.Sections, sources));
    }

    private static string? TitleEn(PostEnvelope envelope) =>
        envelope.Extras.TryGetValue(PostTagsExtras, out var tags) && tags.ValueKind == JsonValueKind.Object
            && tags.TryGetProperty("titleEn", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString() : null;

    private static Result<SubscriptionPreviewModel> Invalid(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.Validation(message));
    private static Result<SubscriptionPreviewModel> Missing(string message) => Result<SubscriptionPreviewModel>.Fail(AppErrorFactory.NotFound(message));
}
