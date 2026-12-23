using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Holds the error catalogue of the registration contract.</summary>
public static class RegistrationErrors
{
    /// <summary>Creates the error for a malformed request.</summary>
    /// <param name="message">What is malformed.</param>
    public static AppError Invalid(string message) => AppErrorFactory.Validation(message);

    /// <summary>Creates the error for an unknown tenant.</summary>
    /// <param name="tenantId">The identifier no tenant has.</param>
    public static AppError TenantNotFound(Guid tenantId) => AppErrorFactory.NotFound($"No tenant has the id {tenantId}.");

    /// <summary>Creates the error for a slug another tenant holds.</summary>
    /// <param name="slug">The taken slug.</param>
    public static AppError TenantSlugTaken(string slug) => AppErrorFactory.Conflict($"A tenant with the slug '{slug}' exists.");

    /// <summary>Creates the error for an unknown API key.</summary>
    /// <param name="keyId">The identifier no key has.</param>
    public static AppError ApiKeyNotFound(Guid keyId) => AppErrorFactory.NotFound($"No API key has the id {keyId}.");

    /// <summary>Creates the error for an unknown content source.</summary>
    /// <param name="contentSourceId">The identifier no content source has.</param>
    public static AppError ContentSourceNotFound(Guid contentSourceId) => AppErrorFactory.NotFound($"No content source has the id {contentSourceId}.");

    /// <summary>Creates the error for a content source key another content source already holds.</summary>
    /// <param name="key">The taken key.</param>
    public static AppError ContentSourceExists(string key) =>
        AppErrorFactory.Conflict($"The pool already has a content source with the key '{key}'.");

    /// <summary>Creates the error for a publisher name another publisher's key already holds.</summary>
    /// <param name="name">The taken name, as declared.</param>
    /// <param name="holderKey">The key of the publisher that holds the name.</param>
    /// <param name="key">The key that declared the name.</param>
    public static AppError ContentPublisherNameTaken(string name, string holderKey, string key) =>
        AppErrorFactory.Conflict($"The publisher name '{name}' belongs to the publisher '{holderKey}'; the key '{key}' cannot take it.");

    /// <summary>Creates the error for an address another content source of the same type already reads.</summary>
    /// <param name="platformInstanceType">The platform the content source publishes on.</param>
    /// <param name="url">The taken address, canonical.</param>
    public static AppError ContentSourceAddressTaken(PlatformInstanceType platformInstanceType, string url) =>
        AppErrorFactory.Conflict($"The pool already has a {platformInstanceType} content source at '{url}'.");

    /// <summary>Creates the error for an unknown content publisher.</summary>
    /// <param name="contentPublisherId">The identifier no publisher has.</param>
    public static AppError ContentPublisherNotFound(Guid contentPublisherId) => AppErrorFactory.NotFound($"No content publisher has the id {contentPublisherId}.");

    /// <summary>Creates the error for a content publisher key no publisher holds.</summary>
    /// <param name="contentPublisherKey">The key no publisher holds.</param>
    public static AppError ContentPublisherKeyNotFound(string contentPublisherKey) => AppErrorFactory.NotFound($"No content publisher has the key '{contentPublisherKey}'.");

    /// <summary>Creates the error for an unknown pipeline.</summary>
    /// <param name="pipelineId">The identifier no pipeline has.</param>
    public static AppError PipelineNotFound(Guid pipelineId) => AppErrorFactory.NotFound($"No pipeline has the id {pipelineId}.");

    /// <summary>Creates the error for a pipeline identity that exists.</summary>
    /// <param name="scopeKey">The scope key both share.</param>
    public static AppError PipelineExists(string scopeKey) =>
        AppErrorFactory.Conflict($"A pipeline over this content source with the scope '{scopeKey}' exists; join it instead.");

    /// <summary>Creates the error for an update that moves a planned pipeline to another scope.</summary>
    /// <param name="targetKey">The key of the plan target the pipeline collects.</param>
    public static AppError PipelineScopePlanned(string targetKey) =>
        AppErrorFactory.Conflict($"The source's plan sets the scope of the target '{targetKey}'; change its URL in the plan.");
}
