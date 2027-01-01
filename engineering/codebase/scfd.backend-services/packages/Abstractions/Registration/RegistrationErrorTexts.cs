using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Holds the texts of <see cref="RegistrationErrors"/>.</summary>
public static class RegistrationErrorTexts
{
    /// <summary>Holds the text for an unknown tenant.</summary>
    public static readonly ErrorText TenantNotFound = new("tenants.not_found", "No tenant has the id {tenantId}.");

    /// <summary>Holds the text for a slug another tenant holds.</summary>
    public static readonly ErrorText TenantSlugTaken = new("tenants.slug_taken",
        "A tenant with the slug '{slug}' exists.");

    /// <summary>Holds the text for a slug of other characters than a slug takes.</summary>
    public static readonly ErrorText TenantSlugMalformed = new("tenants.slug_malformed",
        "The slug takes lowercase letters, digits and inner hyphens.");

    /// <summary>Holds the text for a key without a scope.</summary>
    public static readonly ErrorText ApiKeyScopesMissing = new("api_keys.scopes_missing",
        "An API key must grant at least one scope.");

    /// <summary>Holds the text for a scope of the operator key.</summary>
    public static readonly ErrorText ApiKeyScopeOperator = new("api_keys.scope_operator",
        "The scope '{Scope}' belongs to the operator key and is never issued to a tenant.");

    /// <summary>Holds the text for an unknown scope.</summary>
    public static readonly ErrorText ApiKeyScopeUnknown = new("api_keys.scope_unknown",
        "The scope '{Scope}' is not an SCFD scope.");

    /// <summary>Holds the text for an expiry that has passed.</summary>
    public static readonly ErrorText ApiKeyExpiryPassed = new("api_keys.expiry_passed",
        "An API key must expire in the future.");

    /// <summary>Holds the text for an unknown API key.</summary>
    public static readonly ErrorText ApiKeyNotFound = new("api_keys.not_found", "No API key has the id {keyId}.");

    /// <summary>Holds the text for an unknown content source.</summary>
    public static readonly ErrorText ContentSourceNotFound = new("content_sources.not_found",
        "No content source has the id {contentSourceId}.");

    /// <summary>Holds the text for a content source key another content source holds.</summary>
    public static readonly ErrorText ContentSourceExists = new("content_sources.key_taken",
        "The pool already has a content source with the key '{key}'.");

    /// <summary>Holds the text for an address another content source of the same type reads.</summary>
    public static readonly ErrorText ContentSourceAddressTaken = new("content_sources.address_taken",
        "The pool already has a {platformInstanceType} content source at '{url}'.");

    /// <summary>Holds the word for a source that is a website, on no named platform.</summary>
    public static readonly ErrorText Website = new("content_sources.website", "Other");

    /// <summary>Holds the text for a publisher name another publisher holds.</summary>
    public static readonly ErrorText ContentPublisherNameTaken = new("content_publishers.name_taken",
        "The publisher name '{name}' belongs to the publisher '{holderKey}'; the key '{key}' cannot take it.");

    /// <summary>Holds the text for an unknown pipeline.</summary>
    public static readonly ErrorText PipelineNotFound = new("pipelines.not_found",
        "No pipeline has the id {pipelineId}.");

    /// <summary>Holds the text for a pipeline identity that exists.</summary>
    public static readonly ErrorText PipelineExists = new("pipelines.scope_taken",
        "A pipeline over this content source with the scope '{scopeKey}' exists; join it instead.");

    /// <summary>Holds the text for an update that moves a planned pipeline to another scope.</summary>
    public static readonly ErrorText PipelineScopePlanned = new("pipelines.scope_planned",
        "The source's plan sets the scope of the target '{targetKey}'; change its URL in the plan.");
}
