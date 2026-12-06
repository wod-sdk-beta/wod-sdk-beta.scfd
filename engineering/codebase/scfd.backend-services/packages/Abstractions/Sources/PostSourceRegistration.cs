namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a source declared in code: its identity, its publisher and its posture.</summary>
/// <remarks>No route or contract call takes it: the host's code declares sources, each under a publisher code declared. The
/// posture switches ship permissive; a ban or a takedown later changes one value, never the schema.</remarks>
public sealed record PostSourceRegistration
{

    /// <summary>Gets the kind of origin the source is.</summary>
    public required PostSourceFamily Family { get; init; }

    /// <summary>Gets the source's identity: a host for web families (a URL is reduced to its host), <c>tg:{username}</c>
    /// for Telegram, an account username for Instagram; normalized on save and unique per container and family.</summary>
    public required string Handle { get; init; }

    /// <summary>Gets the code-declared publisher the source belongs to; required, so a source never takes a publisher from its
    /// handle.</summary>
    public required Guid PostPublisherId { get; init; }

    /// <summary>Gets the route class the source is read through; required.</summary>
    public required PostSourcePosture Posture { get; init; }

    /// <summary>Gets the operator's collecting switch.</summary>
    public PostSourcePermission Permission { get; init; } = PostSourcePermission.Open;

    /// <summary>Gets whether a model may read the source's text: <see cref="ModelProcessing"/> is not
    /// <see cref="ModelProcessingMode.Off"/>. The older switch: <c>true</c> maps to <see cref="ModelProcessingMode.Auto"/>
    /// and <c>false</c> to <see cref="ModelProcessingMode.Off"/>; send one of the two.</summary>
    public bool IsAiAllowed
    {
        get => ModelProcessing != ModelProcessingMode.Off;
        init
        {
            if (value != IsAiAllowed)
                ModelProcessing = value ? ModelProcessingMode.Auto : ModelProcessingMode.Off;
        }
    }

    /// <summary>Gets how a model may process the source's posts; automatic by default.</summary>
    public ModelProcessingMode ModelProcessing { get; init; } = ModelProcessingMode.Auto;

    /// <summary>Gets whether fetches obey the host's <c>robots.txt</c>; a declaration of any other value is refused (the
    /// <c>robots-ignore</c> rule).</summary>
    public RobotsPolicy RobotsPolicy { get; init; } = RobotsPolicy.Obey;

    /// <summary>Gets how close the source is to the thing it reports, 0–100 (organizer 80, aggregator 50, repost 20).</summary>
    public int Authority { get; init; } = PostSourceConstants.DefaultAuthority;

    /// <summary>Gets the retention class, one of <see cref="PostSourceConstants.RetentionClasses"/>.</summary>
    public string RetentionClass { get; init; } = PostSourceConstants.StandardRetentionClass;

    /// <summary>Gets the deletion-check policy key, one of <see cref="PostSourceConstants.CheckPolicies"/>; the family's default
    /// when null.</summary>
    public string? CheckPolicy { get; init; }

    /// <summary>Gets the operator's capability limits for the source's steps.</summary>
    public CapabilityPolicy? CapabilityPolicy { get; init; }
}
