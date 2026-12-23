namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Holds what a read may promise of a source whose package its host did not load.</summary>
/// <remarks>Stored facts pass unchanged; only what the host would run is dropped.</remarks>
public static class ContentSourceAvailabilityRules
{
    /// <summary>Returns the overview as built; an unavailable one is idle, with no next run and no manual action.</summary>
    /// <param name="overview">The overview built from the stored rows.</param>
    public static ContentSourceOverviewModel Limit(ContentSourceOverviewModel overview)
    {
        ArgumentNullException.ThrowIfNull(overview);

        return overview.IsAvailable ? overview : overview with
        {
            Status = ContentSourceCollectionStatus.Idle,
            NextPostFollowUpCaptureAt = null,
            Sections = [.. overview.Sections.Select(section => section with
            {
                IsCollecting = false, NextDueAt = null, NextWorkType = null, PostFollowUpCaptureType = null,
            })],
        };
    }

    /// <summary>Returns a summary stage as built; on an unavailable source it has no next run.</summary>
    /// <param name="stage">The stage built from the stored rows.</param>
    /// <param name="isAvailable">Whether the host loaded the source's package.</param>
    public static ContentSourceStageSummaryModel Limit(ContentSourceStageSummaryModel stage, bool isAvailable)
    {
        ArgumentNullException.ThrowIfNull(stage);

        return isAvailable ? stage : stage with { NextDueAt = null, IsOverdue = false };
    }
}
