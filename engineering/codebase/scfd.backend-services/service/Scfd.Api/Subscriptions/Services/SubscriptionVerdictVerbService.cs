using Scfd.Api.Configurations;
using Scfd.Api.Subscriptions.Formatters;
using Scfd.Api.Subscriptions.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

namespace Scfd.Api.Subscriptions.Services;

/// <summary>Answers the <c>subscriptions</c> commands that judge posts and write nothing: preview, diff, explain.</summary>
internal sealed class SubscriptionVerdictVerbService(
    IServiceProvider services,
    TextWriter error,
    CancellationToken ct)
{
    private const int DefaultDiffLimit = 50;
    private const int DefaultSamples = 10;

    internal async Task<object> PreviewAsync(
        SubscriptionModel subscription,
        SubscriptionSelector selector,
        SubscriptionsRequest request)
    {
        var preview = services.GetRequiredService<ISubscriptionPreviewBroker>();
        var model = (await preview.PreviewAsync(new SubscriptionPreviewRequest
        {
            TenantId = subscription.TenantId,
            Selector = selector,
            Schema = subscription.Schema,
            SinceUtc = request.Since,
            Samples = request.Samples ?? DefaultSamples,
        }, ct)).ValueOrRefuse();

        string label = SubscriptionTextFormatter.Label(subscription);
        await error.WriteLineAsync($"{label} v{subscription.SelectorVersion} since {SubscriptionTextFormatter.Time(model.SinceUtc)}: "
            + $"{model.Considered} considered, {model.Tagged} tagged, "
            + $"{model.Matched} matched, {model.NoMatch} no match, {model.Pending} pending" + (model.IsTruncated ? " (truncated)" : ""));
        await WriteUnextractedAsync(model.Unextracted);
        foreach (var clause in model.Clauses)
            await error.WriteLineAsync($"  {clause.Clause} adds {clause.Adds} removes {clause.Removes}");
        foreach (var source in model.ContentSources)
            await error.WriteLineAsync($"  source {source.Name ?? source.ContentSourceId.ToString("D")}: "
                + $"{source.Considered} considered, {source.Matched} matched, {source.Pending} pending");

        return new
        {
            subscription = label,
            selectorVersion = subscription.SelectorVersion,
            sinceUtc = model.SinceUtc,
            considered = model.Considered,
            tagged = model.Tagged,
            matched = model.Matched,
            unextracted = model.Unextracted,
            noMatch = model.NoMatch,
            pending = model.Pending,
            isTruncated = model.IsTruncated,
            contentSources = model.ContentSources,
            clauses = model.Clauses,
            samples = model.Samples.Select(Cleaned).ToArray(),
            nearMisses = model.NearMisses.Select(Cleaned).ToArray(),
        };
    }

    internal async Task<object> DiffAsync(SubscriptionModel subscription, SubscriptionsRequest request)
    {
        var operations = services.GetRequiredService<ISubscriptionOperationsBroker>();
        var diff = (await operations.DiffAsync(new SelectorDiffRequest
        {
            SubscriptionId = subscription.Id,
            FilterKey = request.Against!,
            SinceUtc = request.Since,
            Limit = request.Limit ?? DefaultDiffLimit,
            ShouldIncludeItems = !request.IsCountsOnly,
            ShouldIncludePending = request.IsPendingIncluded,
        }, ct)).ValueOrRefuse();

        await error.WriteLineAsync($"{diff.Subscription} v{diff.SelectorVersion} against {diff.FilterKey} "
            + $"since {SubscriptionTextFormatter.Time(diff.SinceUtc)}: {diff.Posts} posts, "
            + $"{diff.OutOfScope} out of scope, {diff.Both} both, {diff.FilterOnly} filter only, {diff.SelectorOnly} selector only, {diff.Neither} neither, "
            + $"{diff.Pending} pending, {diff.FilterUndecided} filter undecided");
        await WriteUnextractedAsync(diff.Unextracted);
        foreach (var item in diff.Items)
        {
            string verdict = EnumNameMapper<SelectorVerdictType>.ToLabel(item.SelectorVerdictType, CaseStyle.Camel);
            await error.WriteLineAsync($"  {item.PostId:D} filter {item.Filter} selector {verdict} "
                + $"[{string.Join(", ", item.Clauses)}] {item.ContentSource ?? "-"}");
        }

        return diff;
    }

    internal async Task<object> ExplainAsync(SubscriptionModel subscription, Guid post)
    {
        var operations = services.GetRequiredService<ISubscriptionOperationsBroker>();
        var model = (await operations.ExplainAsync(subscription.Id, post, ct)).ValueOrRefuse();
        string label = SubscriptionTextFormatter.Label(subscription);
        string verdict = EnumNameMapper<SelectorVerdictType>.ToLabel(model.VerdictType, CaseStyle.Camel);
        await error.WriteLineAsync($"{label} v{subscription.SelectorVersion}: post {model.PostId:D} revision {model.Revision} is {verdict} "
            + $"[{string.Join(", ", model.Clauses)}], log holds {SubscriptionTextFormatter.Lower(model.HeldStatus)}");

        return new
        {
            subscription = label,
            selectorVersion = subscription.SelectorVersion,
            postId = model.PostId,
            revision = model.Revision,
            heldStatus = model.HeldStatus,
            verdictType = model.VerdictType,
            clauses = model.Clauses,
            context = model.Context,
            subjectType = model.SubjectType,
            domains = model.Domains,
            topics = model.Topics,
        };
    }

    /// <summary>Says how many of the selector's posts lack extracted fields until an operator asks for them.</summary>
    private async Task WriteUnextractedAsync(int count)
    {
        if (count > 0)
            await error.WriteLineAsync($"  {count} matched without extraction: no operator asks for their topic or source");
    }

    private static object Cleaned(PreviewPost post)
    {
        return new
        {
            postId = post.PostId,
            revision = post.Revision,
            title = SubscriptionOperationsBroker.Clean(post.Title),
            titleEn = SubscriptionOperationsBroker.Clean(post.TitleEn),
            verdictType = post.VerdictType,
            clauses = post.Clauses,
            lastUpdatedAtUtc = post.LastUpdatedAtUtc,
        };
    }
}
