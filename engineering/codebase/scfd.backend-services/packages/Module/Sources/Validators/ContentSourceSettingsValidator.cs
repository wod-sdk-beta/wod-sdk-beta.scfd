using FluentValidation;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Validators;

/// <summary>Validates a content source settings row before it is written.</summary>
internal sealed class ContentSourceSettingsValidator : AbstractValidator<ContentSourceSettingsEntity>
{
    /// <summary>Creates the validator with the settings' rules.</summary>
    public ContentSourceSettingsValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(settings => settings.Id)
            .NotEmpty();

        RuleFor(settings => settings.ContentSourceId)
            .NotEmpty();

        RuleFor(settings => settings.ModelProcessingModeType)
            .IsInEnum();

        RuleFor(settings => settings.RobotsPolicyType)
            .IsInEnum();

        RuleFor(settings => settings.RetentionClass)
            .NotEmpty();

        RuleFor(settings => settings.CapabilityPolicy)
            .NotEmpty();

        RuleFor(settings => settings.Status)
            .IsInEnum();
    }
}
