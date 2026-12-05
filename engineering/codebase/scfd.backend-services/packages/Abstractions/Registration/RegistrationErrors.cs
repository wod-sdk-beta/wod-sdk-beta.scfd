using WoW.Two.Sdk.Beta.Be.Foundation.Errors;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Registration;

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

    /// <summary>Creates the error for an unknown source.</summary>
    /// <param name="postSourceId">The identifier no source has.</param>
    public static AppError PostSourceNotFound(Guid postSourceId) => AppErrorFactory.NotFound($"No source has the id {postSourceId}.");

    /// <summary>Creates the error for a handle another source of the family holds in the container.</summary>
    /// <param name="handle">The taken handle.</param>
    public static AppError PostSourceExists(string handle) =>
        AppErrorFactory.Conflict($"The pool already has a source with the handle '{handle}' in this family.");

    /// <summary>Creates the error for an unknown post publisher.</summary>
    /// <param name="postPublisherId">The identifier no publisher has.</param>
    public static AppError PostPublisherNotFound(Guid postPublisherId) => AppErrorFactory.NotFound($"No post publisher has the id {postPublisherId}.");

    /// <summary>Creates the error for an unknown pipeline.</summary>
    /// <param name="pipelineId">The identifier no pipeline has.</param>
    public static AppError PipelineNotFound(Guid pipelineId) => AppErrorFactory.NotFound($"No pipeline has the id {pipelineId}.");

    /// <summary>Creates the error for a pipeline identity that exists.</summary>
    /// <param name="scopeKey">The scope key both share.</param>
    public static AppError PipelineExists(string scopeKey) =>
        AppErrorFactory.Conflict($"A pipeline over this source with the scope '{scopeKey}' exists; join it instead.");
}
