namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents the declaration specification of a post source.</summary>
public sealed record PostSourceRegistration
{

    /// <summary>Gets the kind of origin the source is.</summary>
    public required PostSourceFamily Family { get; init; }

    /// <summary>Gets the source's handle within its family.</summary>
    public required string Handle { get; init; }

    /// <summary>Gets the source's publisher.</summary>
    public required Guid PostPublisherId { get; init; }

    /// <summary>Gets the route class the source is read through.</summary>
    public required PostSourcePosture Posture { get; init; }

    /// <summary>Gets the operator's collecting switch.</summary>
    public PostSourcePermission Permission { get; init; } = PostSourcePermission.Open;

    /// <summary>Gets whether a model may read the source's text.</summary>
    /// <remarks>Setting this alias to a different value sets the mode to automatic or off.</remarks>
    public bool IsAiAllowed
    {
        get => ModelProcessing != ModelProcessingMode.Off;
        init
        {
            if (value != IsAiAllowed)
                ModelProcessing = value ? ModelProcessingMode.Auto : ModelProcessingMode.Off;
        }
    }

    /// <summary>Gets how a model may access the source's posts.</summary>
    public ModelProcessingMode ModelProcessing { get; init; } = ModelProcessingMode.Auto;

    /// <summary>Gets the source's policy for <c>robots.txt</c>.</summary>
    public RobotsPolicy RobotsPolicy { get; init; } = RobotsPolicy.Obey;

    /// <summary>Gets the source's proximity score to what it reports.</summary>
    public int Authority { get; init; } = PostSourceConstants.DefaultAuthority;

    /// <summary>Gets the classification for how long the source's records are kept.</summary>
    public string RetentionClass { get; init; } = PostSourceConstants.StandardRetentionClass;

    /// <summary>Gets the source's deletion-check policy key.</summary>
    public string? CheckPolicy { get; init; }

    /// <summary>Gets the operator's capability limits for the source's steps.</summary>
    public CapabilityPolicy? CapabilityPolicy { get; init; }
}
