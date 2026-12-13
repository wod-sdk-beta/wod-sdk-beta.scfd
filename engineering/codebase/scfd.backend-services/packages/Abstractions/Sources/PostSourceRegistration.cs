using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a post source registration in an SCFD host.</summary>
/// <remarks>Declaring a held key again overwrites the held source's pause and model mode from this declaration.</remarks>
public sealed record PostSourceRegistration
{
    /// <summary>Gets the post source's specification.</summary>
    /// <remarks>Registration refuses an undeclared <see cref="ContentSourceSpec.ContentPublisherKey"/>.</remarks>
    public required ContentSourceSpec Spec { get; init; }

    /// <summary>Gets the operator's collecting switch.</summary>
    public PostSourcePermission Permission { get; init; } = PostSourcePermission.Open;

    /// <summary>Gets whether the source is declared paused: its master pause stops every pipeline's collection.</summary>
    public bool IsPaused { get; init; }

    /// <summary>Gets whether a model may read the source's text.</summary>
    /// <remarks>Setting this alias to a different value sets the mode to automatic or off.</remarks>
    public bool IsAiAllowed
    {
        get => ModelProcessingModeType != ModelProcessingModeType.Off;
        init
        {
            if (value != IsAiAllowed)
                ModelProcessingModeType = value ? ModelProcessingModeType.Auto : ModelProcessingModeType.Off;
        }
    }

    /// <summary>Gets how a model may access the source's posts.</summary>
    public ModelProcessingModeType ModelProcessingModeType { get; init; } = ModelProcessingModeType.Auto;

    /// <summary>Gets the source's policy for <c>robots.txt</c>.</summary>
    public RobotsPolicyType RobotsPolicyType { get; init; } = RobotsPolicyType.Obey;

    /// <summary>Gets the classification for how long the source's records are kept.</summary>
    public string RetentionClass { get; init; } = RegistrationConstants.StandardRetentionClass;

    /// <summary>Gets the operator's capability limits for the source's steps.</summary>
    public CapabilityPolicy? CapabilityPolicy { get; init; }
}
