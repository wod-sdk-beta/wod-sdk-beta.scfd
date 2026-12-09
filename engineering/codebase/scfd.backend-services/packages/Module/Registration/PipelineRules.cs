using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Holds the rules that tie a pipeline to its source.</summary>
internal static class PipelineRules
{
    /// <summary>Validates that the source can carry a pipeline: its permission is not denied.</summary>
    public static AppError? ValidatePostSource(PostSourcePermission permission) =>
        permission == PostSourcePermission.Denied
            ? RegistrationErrors.Invalid("The post source's permission is denied; nothing may be scheduled over it.")
            : null;

    /// <summary>Returns a new pipeline's state: active over an open or granted source, else waiting for approval.</summary>
    public static PipelineStatus InitialState(PostSourcePermission permission) =>
        permission is PostSourcePermission.Open or PostSourcePermission.Granted ? PipelineStatus.Active : PipelineStatus.PendingApproval;
}
