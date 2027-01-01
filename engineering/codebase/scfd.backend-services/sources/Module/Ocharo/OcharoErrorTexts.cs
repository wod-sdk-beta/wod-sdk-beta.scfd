using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Holds the error texts of Ocharo's setup, selector and catalog.</summary>
internal static class OcharoErrorTexts
{
    /// <summary>Holds the text for a selector reset that does not ask for the selector.</summary>
    internal static readonly ErrorText SelectorResetWithoutSelector = new("ocharo.selector_reset_without_selector",
        "A selector reset needs the selector: ask for both.");

    /// <summary>Holds the text for an Instagram cadence that names no publisher or comes with the schedules.</summary>
    internal static readonly ErrorText InstagramCadenceConflict = new("ocharo.instagram_cadence_conflict",
        "Select named publishers for Instagram checks and use the Instagram cadence alone.");

    /// <summary>Holds the text for a publisher selected twice.</summary>
    internal static readonly ErrorText PublisherRepeated = new("ocharo.publisher_repeated",
        "Select each publisher once.");

    /// <summary>Holds the text for a publisher the registry does not hold.</summary>
    internal static readonly ErrorText PublisherUnknown = new("ocharo.publisher_unknown",
        "Select publisher IDs from the Ocharo content source registry.");

    /// <summary>Holds the text for selected publishers that no registered collector reads.</summary>
    internal static readonly ErrorText PublisherWithoutCollector = new("ocharo.publisher_without_collector",
        "No selected collector for {publishers}. Check the channel mode and provider options in the registry.");

    /// <summary>Holds the text for an Instagram channel without a public profile address.</summary>
    internal static readonly ErrorText InstagramSeedInvalid = new("ocharo.instagram_seed_invalid",
        "An Instagram registry channel needs a public publisher profile URL.");

    /// <summary>Holds the text for a Telegram channel without a preview address.</summary>
    internal static readonly ErrorText TelegramSeedInvalid = new("ocharo.telegram_seed_invalid",
        "A Telegram registry channel needs the public preview URL of one channel, {url}.");

    /// <summary>Holds the text for an existing source that reads under another robots posture.</summary>
    internal static readonly ErrorText SourcePostureDiffers = new("ocharo.source_posture_differs",
        "An existing content source has a different robots posture. Review it before applying this registry.");

    /// <summary>Holds the text for an existing Ocharo pipeline that uses AI.</summary>
    internal static readonly ErrorText PipelineEnablesAi = new("ocharo.pipeline_enables_ai",
        "An existing Ocharo pipeline enables AI. Review it before using this registry.");

    /// <summary>Holds the text for a tenant setup has not created.</summary>
    internal static readonly ErrorText TenantMissing = new("ocharo.tenant_missing",
        "Tenant {slug} does not exist yet; run ocharo setup first.");

    /// <summary>Holds the text for a selector publisher the instance has not provisioned.</summary>
    internal static readonly ErrorText PublisherNotProvisioned = new("ocharo.publisher_not_provisioned",
        "Publisher {publisher} is not provisioned; run setup with --publisher {publisher}.");

    /// <summary>Holds the text for a selector that follows a registry with no provisioned publisher.</summary>
    internal static readonly ErrorText NoPublisherProvisioned = new("ocharo.no_publisher_provisioned",
        "No registry publisher is provisioned; run setup.");

    /// <summary>Holds the text for an unknown catalog entry of an Ocharo publisher.</summary>
    internal static readonly ErrorText CatalogEntryNotFound = new("content_source_catalog.ocharo_entry_not_found",
        "No Ocharo catalog entry has the key '{key}'.");
}
