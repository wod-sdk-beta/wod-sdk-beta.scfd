using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;

/// <summary>Creates the one failure a content package sync returns.</summary>
internal static class ContentPackageSyncErrors
{
    /// <summary>Creates the failure of a stage that stopped without a range.</summary>
    /// <param name="stageType">The stage that stopped the sync.</param>
    /// <param name="cause">The typed cause; the failure takes its type.</param>
    /// <param name="contentSourceKey">The key of the source concerned, when known.</param>
    /// <param name="contentPublisherKey">The key of the publisher concerned, when known.</param>
    /// <returns>The failure.</returns>
    public static ContentPackageSyncError CauseFailed(
        ContentPackageSyncStageType stageType,
        AppError cause,
        ContentSourceKey? contentSourceKey,
        OrganizationKey? contentPublisherKey)
    {
        ArgumentNullException.ThrowIfNull(cause);

        return new ContentPackageSyncError
        {
            Type = cause.Type,
            Message = MessageOf(stageType),
            StageType = stageType,
            ContentSourceKey = contentSourceKey,
            ContentPublisherKey = contentPublisherKey,
            Cause = cause,
        };
    }

    /// <summary>Creates the failure of a range the repository rejected.</summary>
    /// <param name="stageType">The stage that stopped the sync.</param>
    /// <param name="failures">The range's failures, in the repository's order.</param>
    /// <param name="contentSourceKey">The key of the first failed source input, when known.</param>
    /// <param name="contentPublisherKey">The key of the first failed publisher input, when known.</param>
    /// <returns>The failure; it takes the type of the first cause.</returns>
    public static ContentPackageSyncError RangeFailed(
        ContentPackageSyncStageType stageType,
        IReadOnlyList<RangeWriteFailureModel> failures,
        ContentSourceKey? contentSourceKey,
        OrganizationKey? contentPublisherKey)
    {
        ArgumentNullException.ThrowIfNull(failures);

        return new ContentPackageSyncError
        {
            Type = failures.Count > 0 ? failures[0].Error.Type : AppErrorType.Unexpected,
            Message = MessageOf(stageType),
            StageType = stageType,
            ContentSourceKey = contentSourceKey,
            ContentPublisherKey = contentPublisherKey,
            Failures = failures,
        };
    }

    private static string MessageOf(ContentPackageSyncStageType stageType)
    {
        return $"The content package sync failed at the {stageType} stage.";
    }
}
