using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a registered post source.</summary>
public sealed record PostSourceModel : IHasId<Guid>
{
    /// <inheritdoc />
    public required Guid Id { get; init; }

    /// <summary>Gets the source's unique snake_case key.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the source's type: the platform it publishes on.</summary>
    public required PostSourceType Type { get; init; }

    /// <summary>Gets the source's canonical address.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the way the source is read.</summary>
    public required PostSourceReadMethod ReadMethod { get; init; }

    /// <summary>Gets the source's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the source's publisher identifier.</summary>
    public required Guid PostPublisherId { get; init; }

    /// <summary>Gets the source's collection permission.</summary>
    public PostSourcePermission Permission { get; init; }

    /// <summary>Gets whether the source allows model processing.</summary>
    /// <remarks>Setting this alias changes the processing mode only when its current value disagrees.</remarks>
    public bool IsAiAllowed
    {
        get => ModelProcessingModeType != ModelProcessingModeType.Off;
        init
        {
            if (value != IsAiAllowed)
                ModelProcessingModeType = value ? ModelProcessingModeType.Auto : ModelProcessingModeType.Off;
        }
    }

    /// <summary>Gets the source's model processing mode.</summary>
    public ModelProcessingModeType ModelProcessingModeType { get; init; }

    /// <summary>Gets the source's policy for <c>robots.txt</c>.</summary>
    public required RobotsPolicyType RobotsPolicyType { get; init; }

    /// <summary>Gets the source's retention class.</summary>
    public required string RetentionClass { get; init; }

    /// <summary>Gets the source's check policy key.</summary>
    public string? CheckPolicy { get; init; }

    /// <summary>Gets the source's capability policy.</summary>
    public required CapabilityPolicy CapabilityPolicy { get; init; }

    /// <summary>Gets the source's catalog entry key.</summary>
    public string? CatalogKey { get; init; }

    /// <summary>Gets whether the source is enabled in the host's catalog.</summary>
    public bool IsTurnedOn { get; init; } = true;

    /// <summary>Gets the source's state.</summary>
    public required PostSourceStatus Status { get; init; }

    /// <summary>Gets when the source entered its state (UTC).</summary>
    public required DateTimeOffset StateSinceUtc { get; init; }

    /// <summary>Gets when the source was registered (UTC).</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
