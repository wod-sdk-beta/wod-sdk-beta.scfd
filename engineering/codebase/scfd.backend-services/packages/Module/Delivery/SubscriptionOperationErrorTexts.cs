using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Holds the texts of a selector subscription's cutover: diff, explain and adopt.</summary>
public static class SubscriptionOperationErrorTexts
{
    /// <summary>Holds the text for a diff without its request.</summary>
    public static readonly ErrorText DiffRequired = new("subscriptions.diff_required", "A diff needs its request.");

    /// <summary>Holds the text for a diff window that starts in the future.</summary>
    public static readonly ErrorText DiffWindowInFuture = new("subscriptions.diff_window_in_future",
        "The diff window cannot start in the future.");

    /// <summary>Holds the text for a diff window that reaches too far back.</summary>
    public static readonly ErrorText DiffWindowTooOld = new("subscriptions.diff_window_too_old",
        "The diff window reaches at most {MaxDays} days back.");

    /// <summary>Holds the text for a diff of a channel subscription.</summary>
    public static readonly ErrorText DiffNeedsSelector = new("subscriptions.diff_needs_selector",
        "Only a selector subscription can be compared with a filter.");

    /// <summary>Holds the text for a diff window with more posts than one diff reads.</summary>
    public static readonly ErrorText DiffWindowTooLarge = new("subscriptions.diff_window_too_large",
        "The window holds more than {max} posts; narrow it.");

    /// <summary>Holds the text for an explanation on a channel subscription.</summary>
    public static readonly ErrorText ExplainNeedsSelector = new("subscriptions.explain_needs_selector",
        "Only a selector subscription has a verdict to explain.");

    /// <summary>Holds the text for an adoption without the subscriptions to adopt from.</summary>
    public static readonly ErrorText AdoptionSourcesRequired = new("subscriptions.adoption_sources_required",
        "An adoption needs the subscriptions to adopt from.");

    /// <summary>Holds the text for an adoption from an empty list.</summary>
    public static readonly ErrorText AdoptionSourcesEmpty = new("subscriptions.adoption_sources_empty",
        "An adoption needs at least one subscription to adopt from.");

    /// <summary>Holds the text for a subscription told to adopt from itself.</summary>
    public static readonly ErrorText AdoptionOfItself = new("subscriptions.adoption_of_itself",
        "A subscription cannot adopt its own posts.");

    /// <summary>Holds the text for an adoption into a channel subscription.</summary>
    public static readonly ErrorText AdoptionNeedsSelector = new("subscriptions.adoption_needs_selector",
        "Only a selector subscription adopts posts.");

    /// <summary>Holds the text for an adoption into a subscription that is not active.</summary>
    public static readonly ErrorText AdoptionNeedsActive = new("subscriptions.adoption_needs_active",
        "Only an active selector subscription adopts posts.");

    /// <summary>Holds the text for a subscription that changed while an adoption judged its posts.</summary>
    public static readonly ErrorText AdoptionOutdated = new("subscriptions.adoption_outdated",
        "The subscription changed while its posts were judged; adopt again.");

    /// <summary>Holds the text for an adoption from a subscription that does not exist.</summary>
    public static readonly ErrorText AdoptionSourceNotFound = new("subscriptions.adoption_source_not_found",
        "Subscription {id} not found.");

    /// <summary>Holds the text for an adoption across tenants.</summary>
    public static readonly ErrorText AdoptionAcrossTenants = new("subscriptions.adoption_across_tenants",
        "Every subscription of an adoption belongs to one tenant.");
}
