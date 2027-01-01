using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module;

/// <summary>Finds what a product setup reuses and words what it left as an operator set it.</summary>
/// <remarks>Described in <c>module.md</c>, under What setup leaves alone.</remarks>
internal static class SetupLookup
{
    /// <summary>Finds a selection's pipeline: a planned one by its target's key, any other by its start URL.</summary>
    /// <param name="pipelines">The stored pipelines.</param>
    /// <param name="contentSourceId">The selection's source.</param>
    /// <param name="targetKey">The key of the plan target the selection names, or none for a source without a plan.</param>
    /// <param name="url">The selection's start URL.</param>
    internal static PipelineModel? Pipeline(
        IEnumerable<PipelineModel> pipelines,
        Guid? contentSourceId,
        string? targetKey,
        string url)
    {
        return pipelines.FirstOrDefault(item => item.ContentSourceId == contentSourceId
            && (targetKey is null ? item.Scope.Url == url : item.TargetKey == targetKey));
    }

    /// <summary>Creates the error for a selection whose target has no pipeline in the store.</summary>
    /// <param name="contentSourceKey">The source's key.</param>
    /// <param name="targetKey">The target's key.</param>
    internal static AppError NotPlanned(string contentSourceKey, string targetKey)
    {
        return SetupErrorTexts.TargetNotPlanned.ToError(
            AppErrorType.Conflict, [("targetKey", targetKey), ("contentSourceKey", contentSourceKey)]);
    }

    /// <summary>Finds the one subscription setup keeps: an active one, else a suspended, else an archived one.</summary>
    /// <param name="subscriptions">The tenant's subscriptions.</param>
    /// <param name="isOwn">Whether setup would have made the subscription.</param>
    internal static SubscriptionModel? Subscription(IEnumerable<SubscriptionModel> subscriptions, Func<SubscriptionModel, bool> isOwn)
    {
        return subscriptions.Where(isOwn).MinBy(item => item.Status);
    }

    /// <summary>Words what setup left as an operator set it, to follow the subscription in a verb's line.</summary>
    /// <param name="status">The subscription's status.</param>
    /// <param name="schedulesLeftOff">The schedules setup was asked to turn on and an operator had turned off.</param>
    /// <returns>The note, empty when setup left nothing.</returns>
    internal static string LeftAlone(SubscriptionStatus status, IReadOnlyList<WorkType> schedulesLeftOff)
    {
        return (status == SubscriptionStatus.Active ? "" : $" ({EnumSnakeCaseNames<SubscriptionStatus>.Names[status]} by an operator, left as it is)")
            + (schedulesLeftOff.Count == 0 ? "" : $"; an operator turned {string.Join(" and ", schedulesLeftOff.Select(type => EnumSnakeCaseNames<WorkType>.Names[type]))} off, left off");
    }
}
