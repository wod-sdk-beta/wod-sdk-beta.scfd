using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a post source registration in an SCFD host.</summary>
public sealed record PostSourceRegistration
{
    /// <summary>Gets the source's specification.</summary>
    public required PostSourceSpec Spec { get; init; }

    /// <summary>Gets the source's publisher identifier.</summary>
    public required Guid PostPublisherId { get; init; }

    /// <summary>Gets the operator's collecting switch.</summary>
    public PostSourcePermission Permission { get; init; } = PostSourcePermission.Open;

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

    /// <summary>Gets the source's proximity score to what it reports.</summary>
    public int Authority { get; init; } = PostSourceConstants.DefaultAuthority;

    /// <summary>Gets the classification for how long the source's records are kept.</summary>
    public string RetentionClass { get; init; } = PostSourceConstants.StandardRetentionClass;

    /// <summary>Gets the source's deletion-check policy key.</summary>
    public string? CheckPolicy { get; init; }

    /// <summary>Gets the operator's capability limits for the source's steps.</summary>
    public CapabilityPolicy? CapabilityPolicy { get; init; }
}
