using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Represents the result of provisioning a marketplace intake.</summary>
/// <param name="Profile">The applied profile's key.</param>
/// <param name="TenantId">The consumer's tenant.</param>
/// <param name="Searches">One pipeline and one pull subscription per saved search, in profile order.</param>
/// <param name="ConsumerKey">The consumer's newest active key, or null; its secret only if this call issued it.</param>
public sealed record MarketplaceSetup(
    string Profile,
    Guid TenantId,
    IReadOnlyList<MarketplaceSearchRegistration> Searches,
    MarketplaceConsumerKey? ConsumerKey)
{
    /// <summary>Gets the keys of the catalog entries skipped by setup.</summary>
    /// <remarks>Keys use the form <c>marketplace.{siteKey}</c>.</remarks>
    public IReadOnlyList<string> Skipped { get; init; } = [];
}

/// <summary>Represents the registered pipeline and subscription for one marketplace search.</summary>
/// <param name="Key">The search's key in the profile.</param>
/// <param name="Url">The search URL the pipeline starts from.</param>
/// <param name="ContentSourceId">The site's source the pipeline reads.</param>
/// <param name="PipelineId">The search's pipeline.</param>
/// <param name="SubscriptionId">The <c>wod.post.v1</c> subscription the consumer pulls.</param>
/// <param name="IsImportOnly">Whether the pipeline receives submitted listings.</param>
/// <param name="CanCapture">Whether the source and pipeline are active for scheduled or manual fetching.</param>
public sealed record MarketplaceSearchRegistration(
    string Key,
    string Url,
    Guid ContentSourceId,
    Guid PipelineId,
    Guid SubscriptionId,
    bool IsImportOnly,
    bool CanCapture = false)
{
    /// <summary>Gets the subscription's status; setup leaves one an operator suspended or archived as it is.</summary>
    public required SubscriptionStatus SubscriptionStatus { get; init; }

    /// <summary>Gets the schedules setup was asked to turn on and left off, because an operator turned them off.</summary>
    public IReadOnlyList<WorkType> SchedulesLeftOff { get; init; } = [];
}

/// <summary>Represents a marketplace consumer's tenant API key.</summary>
/// <remarks>The key grants <c>events:read</c> within its tenant.</remarks>
/// <param name="Id">The key's ID, which revocation takes.</param>
/// <param name="Prefix">The key's public prefix, which identifies it in logs.</param>
/// <param name="Secret">Present only in the result of the call that issued it; never readable again.</param>
public sealed record MarketplaceConsumerKey(
    Guid Id,
    string Prefix,
    string? Secret);

/// <summary>What a key action asks of setup.</summary>
public enum MarketplaceKeyActionType
{
    /// <summary>Issue nothing; report the newest active consumer key.</summary>
    None,

    /// <summary>Issue a consumer key when the consumer holds no active one.</summary>
    Issue,

    /// <summary>Revoke every active consumer key and issue a new one.</summary>
    Rotate,
}

/// <summary>Represents the status of a marketplace intake.</summary>
/// <param name="Profile">The profile's key.</param>
/// <param name="TenantId">The consumer's tenant.</param>
/// <param name="Searches">One row per saved search, in profile order.</param>
/// <param name="ActiveKeys">How many active keys the consumer holds.</param>
public sealed record MarketplaceStatus(
    string Profile,
    Guid TenantId,
    IReadOnlyList<MarketplaceSearchStatus> Searches,
    int ActiveKeys);

/// <summary>Represents the provisioning status of one marketplace search.</summary>
/// <param name="Key">The search's key in the profile.</param>
/// <param name="Pipeline">The search's pipeline and schedules, if provisioned.</param>
/// <param name="SubscriptionId">The search's listing subscription ID, if provisioned.</param>
/// <param name="SubscriptionStatus">The subscription's status, if provisioned.</param>
public sealed record MarketplaceSearchStatus(
    string Key,
    PipelineModel? Pipeline,
    Guid? SubscriptionId,
    SubscriptionStatus? SubscriptionStatus);
