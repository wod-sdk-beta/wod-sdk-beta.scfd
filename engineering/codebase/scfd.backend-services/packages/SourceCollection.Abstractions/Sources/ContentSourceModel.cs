using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a registered content source.</summary>
public sealed record ContentSourceModel : IHasId<Guid>
{
    private readonly ModelProcessingModeType? _modelProcessingModeType;

    /// <inheritdoc />
    public required Guid Id { get; init; }

    /// <summary>Gets the source's unique snake_case key.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the source's type: the platform it publishes on.</summary>
    public required PlatformInstanceType PlatformInstanceType { get; init; }

    /// <summary>Gets the source's canonical address.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the way the source is read.</summary>
    public required ContentSourceReadMethod ReadMethod { get; init; }

    /// <summary>Gets the source's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the source's publisher identifier.</summary>
    public required Guid ContentPublisherId { get; init; }

    /// <summary>Gets whether the source allows model processing.</summary>
    /// <remarks>Init reads the switch of old stored runs; <see cref="ModelProcessingModeType"/> wins over it.</remarks>
    public bool IsAiAllowed
    {
        get => ModelProcessingModeType != ModelProcessingModeType.Off;
        init => _modelProcessingModeType ??= value ? ModelProcessingModeType.Auto : ModelProcessingModeType.Off;
    }

    /// <summary>Gets the source's model processing mode.</summary>
    public ModelProcessingModeType ModelProcessingModeType
    {
        get => _modelProcessingModeType ?? ModelProcessingModeType.Off;
        init => _modelProcessingModeType = value;
    }

    /// <summary>Gets the source's policy for <c>robots.txt</c>.</summary>
    public required RobotsPolicyType RobotsPolicyType { get; init; }

    /// <summary>Gets the source's retention class.</summary>
    public required string RetentionClass { get; init; }

    /// <summary>Gets the source's capability policy.</summary>
    public required CapabilityPolicy CapabilityPolicy { get; init; }

    /// <summary>Gets the source's catalog entry key.</summary>
    public string? CatalogKey { get; init; }

    /// <summary>Gets whether the source is enabled in the host's catalog.</summary>
    public bool IsTurnedOn { get; init; } = true;

    /// <summary>Gets the source's state.</summary>
    public required ContentSourceStatus Status { get; init; }

    /// <summary>Gets when the source entered its state (UTC).</summary>
    public required DateTimeOffset StateSinceUtc { get; init; }

    /// <summary>Gets when the source was registered (UTC).</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }
}
