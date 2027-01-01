using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;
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

    private readonly FakePostBroker _posts;
    private readonly IRegistrationBroker _registry;
    private readonly IUtcClock _clock;
    private readonly IValidator<SubscriptionPreviewRequest> _previewValidator;

    /// <summary>Creates a fake over the same registry and post store used by the consumer's other tests.</summary>
    public FakeSubscriptionPreviewBroker(
        FakePostBroker posts,
        IRegistrationBroker registry,
        IUtcClock clock)
    {
        _posts = posts; _registry = registry; _clock = clock;
        _previewValidator = new FluentValidationAdapter<SubscriptionPreviewRequest>([new SubscriptionPreviewRequestValidator(clock)]);
    }

    /// <inheritdoc />
    public async Task<Result<SubscriptionPreviewModel>> PreviewAsync(SubscriptionPreviewRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request is null) return Result<SubscriptionPreviewModel>.Fail(SubscriptionErrors.PreviewSelectorRequired());
        if (_previewValidator.Check(request) is { } invalid) return Result<SubscriptionPreviewModel>.Fail(invalid);

        var (selector, since) = SubscriptionPreviewRules.Read(request, _clock.UtcNow);

        if (await _registry.GetTenantAsync(request.TenantId, cancellationToken) is not Result<TenantModel>.Success { Value.Status: TenantStatus.Active })
            return Result<SubscriptionPreviewModel>.Fail(SubscriptionErrors.TenantInactive());
        if (await FakeDeliveryBroker.FindUnknownReferenceAsync(_registry, selector, cancellationToken) is { } unknown)
            return Result<SubscriptionPreviewModel>.Fail(unknown);

        var sources = await _registry.GetAllContentSourcesAsync(cancellationToken) is Result<IReadOnlyList<ContentSourceModel>>.Success { Value: var listed }
            ? listed.ToDictionary(source => source.Id, source => new PreviewContentSource(source.Name, source.ContentPublisherId)) : [];
        List<PostModel> window;
        (IReadOnlyDictionary<Guid, Guid> ContentPublishers, IReadOnlyDictionary<Guid, SelectorSection> Sections) scope;

        lock (_posts.Gate)
        {
            window = [.. _posts.Snapshot().Where(post => post.MergedInto is null && post.Status != PostStatus.Gone && post.LastUpdatedAtUtc >= since)
                .OrderByDescending(post => post.LastUpdatedAtUtc).ThenByDescending(post => post.Id).Take(SubscriptionPreviewRules.MaxPosts + 1)];
            scope = FakeDeliveryBroker.ReadScope(_registry, _posts, [selector], window);
        }

        bool truncated = window.Count > SubscriptionPreviewRules.MaxPosts;
        if (truncated) window.RemoveAt(window.Count - 1);

        PreviewCandidate[] candidates = [.. window.Select(post => new PreviewCandidate(post.Id, post.Revision, post.Base.Title, TitleEn(post.Base),
            post.LastUpdatedAtUtc, FakeDeliveryBroker.Facts(post, scope.ContentPublishers), IsExtractable(post.Base)))];

        return Result<SubscriptionPreviewModel>.Ok(SubscriptionPreviewRules.Judge(selector, request, since, candidates, truncated, scope.Sections, sources));
    }

    /// <summary>Whether a post is an event or a listing; the fake extracts none of them.</summary>
    private static bool IsExtractable(PostEnvelope envelope)
    {
        return envelope.Tags.Any(tag => SelectorRules.IsAnswerTag(tag) && tag.Tag is "type:event" or "type:listing");
    }

    private static string? TitleEn(PostEnvelope envelope)
    {
        return envelope.Extras.TryGetValue(PostTagsExtras, out var tags) && tags.ValueKind == JsonValueKind.Object
            && tags.TryGetProperty("titleEn", out var title) && title.ValueKind == JsonValueKind.String ? title.GetString() : null;
    }
}
