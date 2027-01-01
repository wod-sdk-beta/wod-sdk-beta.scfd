using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Holds the error catalogue of the registration contract.</summary>
public static class RegistrationErrors
{
    /// <summary>Creates the error for a malformed request.</summary>
    /// <param name="message">What is malformed.</param>
    public static AppError Invalid(string message)
    {
        return AppErrorFactory.Validation(message);
    }

    /// <summary>Creates the error for an unknown tenant.</summary>
    /// <param name="tenantId">The identifier no tenant has.</param>
    public static AppError TenantNotFound(Guid tenantId)
    {
        return RegistrationErrorTexts.TenantNotFound.ToError(AppErrorType.NotFound, [("tenantId", tenantId)]);
    }

    /// <summary>Creates the error for a slug another tenant holds.</summary>
    /// <param name="slug">The taken slug.</param>
    public static AppError TenantSlugTaken(string slug)
    {
        return RegistrationErrorTexts.TenantSlugTaken.ToError(AppErrorType.Conflict, [("slug", slug)]);
    }

    /// <summary>Creates the error for an unknown API key.</summary>
    /// <param name="keyId">The identifier no key has.</param>
    public static AppError ApiKeyNotFound(Guid keyId)
    {
        return RegistrationErrorTexts.ApiKeyNotFound.ToError(AppErrorType.NotFound, [("keyId", keyId)]);
    }

    /// <summary>Creates the error for an unknown content source.</summary>
    /// <param name="contentSourceId">The identifier no content source has.</param>
    public static AppError ContentSourceNotFound(Guid contentSourceId)
    {
        return RegistrationErrorTexts.ContentSourceNotFound.ToError(AppErrorType.NotFound, [("contentSourceId", contentSourceId)]);
    }

    /// <summary>Creates the error for a content source key another content source already holds.</summary>
    /// <param name="key">The taken key.</param>
    public static AppError ContentSourceExists(string key)
    {
        return RegistrationErrorTexts.ContentSourceExists.ToError(AppErrorType.Conflict, [("key", key)]);
    }

    /// <summary>Creates the error for a publisher name another publisher's key already holds.</summary>
    /// <param name="name">The taken name, as declared.</param>
    /// <param name="holderKey">The key of the publisher that holds the name.</param>
    /// <param name="key">The key that declared the name.</param>
    public static AppError ContentPublisherNameTaken(
        string name,
        string holderKey,
        string key)
    {
        return RegistrationErrorTexts.ContentPublisherNameTaken.ToError(AppErrorType.Conflict, [("name", name), ("holderKey", holderKey), ("key", key)]);
    }

    /// <summary>Creates the error for an address another content source of the same type already reads.</summary>
    /// <param name="platformInstanceType">The platform the content source publishes on.</param>
    /// <param name="url">The taken address, canonical.</param>
    public static AppError ContentSourceAddressTaken(PlatformInstanceType platformInstanceType, string url)
    {
        return RegistrationErrorTexts.ContentSourceAddressTaken.ToError(AppErrorType.Conflict,
            [("platformInstanceType", platformInstanceType is PlatformInstanceType.Other ? RegistrationErrorTexts.Website : platformInstanceType), ("url", url)]);
    }

    /// <summary>Creates the error for an unknown pipeline.</summary>
    /// <param name="pipelineId">The identifier no pipeline has.</param>
    public static AppError PipelineNotFound(Guid pipelineId)
    {
        return RegistrationErrorTexts.PipelineNotFound.ToError(AppErrorType.NotFound, [("pipelineId", pipelineId)]);
    }

    /// <summary>Creates the error for a pipeline identity that exists.</summary>
    /// <param name="scopeKey">The scope key both share.</param>
    public static AppError PipelineExists(string scopeKey)
    {
        return RegistrationErrorTexts.PipelineExists.ToError(AppErrorType.Conflict, [("scopeKey", scopeKey)]);
    }

    /// <summary>Creates the error for an update that moves a planned pipeline to another scope.</summary>
    /// <param name="targetKey">The key of the plan target the pipeline collects.</param>
    public static AppError PipelineScopePlanned(string targetKey)
    {
        return RegistrationErrorTexts.PipelineScopePlanned.ToError(AppErrorType.Conflict, [("targetKey", targetKey)]);
    }
}
