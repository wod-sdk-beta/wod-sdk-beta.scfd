using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;

/// <summary>Creates the errors of content source settings writes.</summary>
internal static class ContentSourceSettingsErrors
{
    /// <summary>Creates the error for a model processing mode the enum does not define.</summary>
    /// <returns>The error.</returns>
    public static AppError ModeUndefined() => ValidationError.From(
    [
        new FieldError
        {
            Property = nameof(ContentSourceSettingsEntity.ModelProcessingModeType),
            Code = "ModeUndefined",
            Message = "Supply a defined mode.",
        },
    ]);
}
