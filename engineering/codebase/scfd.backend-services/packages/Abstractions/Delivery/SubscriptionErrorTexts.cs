using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the texts of subscriptions, previews and pulls.</summary>
public static class SubscriptionErrorTexts
{
    /// <summary>Holds the text for a declaration without its body or its context.</summary>
    public static readonly ErrorText DeclarationRequired = new("subscriptions.declaration_required",
        "A subscription and its routing context are required.");

    /// <summary>Holds the text for a channel subscription without its pipeline.</summary>
    public static readonly ErrorText PipelineRequired = new("subscriptions.pipeline_required",
        "A channel subscription needs its pipeline.");

    /// <summary>Holds the text for a name on a channel subscription.</summary>
    public static readonly ErrorText NameWithoutSelector = new("subscriptions.name_without_selector",
        "Only a selector subscription has a name.");

    /// <summary>Holds the text for a pipeline on a selector subscription.</summary>
    public static readonly ErrorText SelectorWithPipeline = new("subscriptions.selector_with_pipeline",
        "A selector subscription follows no pipeline; its sources are in the selector.");

    /// <summary>Holds the text for a filter key on a selector subscription.</summary>
    public static readonly ErrorText SelectorWithFilter = new("subscriptions.selector_with_filter",
        "A selector subscription takes no filter key; its selector is the filter.");

    /// <summary>Holds the text for a selector subscription without a well formed name.</summary>
    public static readonly ErrorText NameMalformed = new("subscriptions.name_malformed",
        "A selector subscription needs a name: a lowercase letter or digit, then up to 63 letters, digits or hyphens.");

    /// <summary>Holds the text for a backfill mode that does not fit its lower bound.</summary>
    public static readonly ErrorText BackfillBoundMismatch = new("subscriptions.backfill_bound_mismatch",
        "A since-backfill requires its lower bound; other modes do not accept one.");

    /// <summary>Holds the text for a backfill that would start in the future.</summary>
    public static readonly ErrorText BackfillInFuture = new("subscriptions.backfill_in_future",
        "The backfill lower bound cannot be in the future.");

    /// <summary>Holds the text for a routing context past its limits.</summary>
    public static readonly ErrorText ContextOutOfLimits = new("subscriptions.context_out_of_limits",
        "Subscription context exceeds its size limits.");

    /// <summary>Holds the text for a filter key this host cannot apply.</summary>
    public static readonly ErrorText FilterUnknown = new("subscriptions.filter_unknown",
        "The requested post filter is not registered or its key is invalid.");

    /// <summary>Holds the text for a schema no consumer can ask for.</summary>
    public static readonly ErrorText SchemaUnknown = new("subscriptions.schema_unknown",
        "The schema is not known; use {PostSchema} or {EventSchema}.");

    /// <summary>Holds the text for a selector change without its selector.</summary>
    public static readonly ErrorText SelectorRequired = new("subscriptions.selector_required",
        "A selector change needs its selector.");

    /// <summary>Holds the text for an overlong name of who changed a selector.</summary>
    public static readonly ErrorText UpdatedByTooLong = new("subscriptions.updated_by_too_long",
        "The changer's name is too long.");

    /// <summary>Holds the text for a change window that starts in the future.</summary>
    public static readonly ErrorText WindowInFuture = new("subscriptions.window_in_future",
        "The window's lower bound cannot be in the future.");

    /// <summary>Holds the text for a change window that reaches too far back.</summary>
    public static readonly ErrorText WindowTooOld = new("subscriptions.window_too_old",
        "The window cannot reach back more than {MaxDays} days.");

    /// <summary>Holds the text for a preview without a selector.</summary>
    public static readonly ErrorText PreviewSelectorRequired = new("subscriptions.preview_selector_required",
        "A preview needs a selector.");

    /// <summary>Holds the text for a sample count out of range.</summary>
    public static readonly ErrorText SamplesOutOfRange = new("subscriptions.samples_out_of_range",
        "Samples must be between {From} and {To}.");

    /// <summary>Holds the text for a preview window that starts in the future.</summary>
    public static readonly ErrorText PreviewWindowInFuture = new("subscriptions.preview_window_in_future",
        "The preview window cannot start in the future.");

    /// <summary>Holds the text for a preview window that reaches too far back.</summary>
    public static readonly ErrorText PreviewWindowTooOld = new("subscriptions.preview_window_too_old",
        "The preview window reaches at most {MaxDays} days back.");

    /// <summary>Holds the text for a state a subscription cannot take.</summary>
    public static readonly ErrorText StateUnknown = new("subscriptions.state_unknown",
        "The subscription state is not one of active, suspended or archived.");

    /// <summary>Holds the text for a cursor that is not one of the subscription's.</summary>
    public static readonly ErrorText CursorInvalid = new("subscriptions.cursor_invalid",
        "The cursor is malformed or belongs to a different subscription.");

    /// <summary>Holds the text for a subscription that is unknown, or that the caller cannot see.</summary>
    public static readonly ErrorText NotFound = new("subscriptions.not_found", "The subscription was not found.");

    /// <summary>Holds the text for a tenant the caller cannot act for.</summary>
    public static readonly ErrorText TenantNotFound = new("subscriptions.tenant_not_found",
        "The tenant was not found.");

    /// <summary>Holds the text for a tenant that is missing or suspended.</summary>
    public static readonly ErrorText TenantInactive = new("subscriptions.tenant_inactive", "Active tenant not found.");

    /// <summary>Holds the text for a channel's pipeline that does not exist.</summary>
    public static readonly ErrorText PipelineNotFound = new("subscriptions.pipeline_not_found", "Pipeline not found.");

    /// <summary>Holds the text for a channel the tenant already has.</summary>
    public static readonly ErrorText ChannelTaken = new("subscriptions.channel_taken",
        "The tenant already has this subscription: the same pipeline, schema, filter and context.");

    /// <summary>Holds the text for a name another subscription of the tenant holds.</summary>
    public static readonly ErrorText NameTaken = new("subscriptions.name_taken",
        "The tenant already has a subscription named '{name}'.");

    /// <summary>Holds the text for a selector change of a channel subscription.</summary>
    public static readonly ErrorText NotASelector = new("subscriptions.not_a_selector",
        "Only a selector subscription has a selector.");

    /// <summary>Holds the text for a selector change of an archived subscription.</summary>
    public static readonly ErrorText ArchivedSelectorLocked = new("subscriptions.archived_selector_locked",
        "An archived subscription cannot change its selector.");

    /// <summary>Holds the text for a state change of an archived subscription.</summary>
    public static readonly ErrorText ArchivedIsFinal = new("subscriptions.archived_is_final",
        "An archived subscription stays archived.");

    /// <summary>Holds the text for a change window with more new posts than one change judges.</summary>
    public static readonly ErrorText WindowTooLarge = new("subscriptions.window_too_large",
        "The window holds more than {max} posts the subscription does not hold; narrow it.");

    /// <summary>Holds the text for a domain key that is no active node of the taxonomy.</summary>
    public static readonly ErrorText TaxonomyNodeInactive = new("subscriptions.taxonomy_node_inactive",
        "Domain key '{key}' is not an active taxonomy node.");

    /// <summary>Holds the text for a source ref that names no stored content publisher.</summary>
    public static readonly ErrorText ContentPublisherUnknown = new("subscriptions.content_publisher_unknown",
        "Content publisher {id} does not exist.");

    /// <summary>Holds the text for a source ref that names no stored content source.</summary>
    public static readonly ErrorText ContentSourceUnknown = new("subscriptions.content_source_unknown",
        "Source {id} does not exist.");

    /// <summary>Holds the text for a source ref that names no stored pipeline.</summary>
    public static readonly ErrorText PipelineUnknown = new("subscriptions.pipeline_unknown",
        "Pipeline {id} does not exist.");

    /// <summary>Holds the text for a caller who may not list subscriptions.</summary>
    public static readonly ErrorText ListForbidden = new("subscriptions.list_forbidden",
        "The caller cannot list subscriptions.");
}
