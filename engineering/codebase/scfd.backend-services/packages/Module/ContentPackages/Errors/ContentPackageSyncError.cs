using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;

/// <summary>Represents the one failure of a content package sync: its stage, the keys it concerns and its cause.</summary>
/// <remarks>Carries no metadata. Described in <c>engineering/sources.md</c>.</remarks>
internal sealed record ContentPackageSyncError : AppError
{
    /// <summary>Gets the stage that stopped the sync.</summary>
    public required ContentPackageSyncStageType StageType { get; init; }

    /// <summary>Gets the key of the source the failure concerns, when it is known.</summary>
    public ContentSourceKey? ContentSourceKey { get; init; }

    /// <summary>Gets the key of the publisher the failure concerns, when it is known.</summary>
    public OrganizationKey? ContentPublisherKey { get; init; }

    /// <summary>Gets the failures of the range that stopped the sync; empty when no range failed.</summary>
    public IReadOnlyList<RangeWriteFailureModel> Failures { get; init; } = [];

    /// <summary>Gets the typed cause of a failure outside a range; none for a range failure.</summary>
    public AppError? Cause { get; init; }
}
