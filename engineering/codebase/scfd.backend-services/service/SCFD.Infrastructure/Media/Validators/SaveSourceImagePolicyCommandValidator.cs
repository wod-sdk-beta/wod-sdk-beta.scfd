using SCFD.Application.Media.Commands;
using FluentValidation;
using WoW.Two.Sdk.Beta.Be.Files.Store;

namespace SCFD.Infrastructure.Media.Validators;

internal sealed class SaveSourceImagePolicyCommandValidator : AbstractValidator<SaveSourceImagePolicyCommand>
{
    internal const string Message = "Choose up to five image presets from s1 through s5.";

    public SaveSourceImagePolicyCommandValidator()
    {
        RuleFor(command => command.PostPresets)
            .Must(presets => presets is { Count: <= 5 } && presets.All(preset => ImageVariantPresets.TryGetWidth(preset, out _)))
            .WithMessage(Message);
    }
}
