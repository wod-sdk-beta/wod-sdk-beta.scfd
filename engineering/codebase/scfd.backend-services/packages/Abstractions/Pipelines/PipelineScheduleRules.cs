namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Reads what a pipeline's schedule rows state beside the stored ones.</summary>
internal static class PipelineScheduleRules
{
    /// <summary>Returns a stage's new settings, still turned off when they leave the switch out and it was.</summary>
    internal static PipelineStageOptions KeepSwitch(PipelineStageOptions stated, PipelineStageOptions? stored)
    {
        return stated with { IsDisabled = stated.IsDisabled ?? stored?.IsDisabled };
    }

    /// <summary>Returns the row as it will run: off when its stage was turned off and it leaves the switch out.</summary>
    /// <param name="stated">The row as sent.</param>
    /// <param name="stored">The stored stage settings of the same work kind, or null.</param>
    internal static ScheduleDeclaration AsItRuns(ScheduleDeclaration stated, PipelineStageOptions? stored)
    {
        return stored?.IsDisabled is true && stated.Stage?.IsDisabled is null
            ? stated with { IsEnabled = false }
            : stated;
    }

    /// <summary>Names a schedule kind in messages: a stage by its full name, any other kind in lower case.</summary>
    internal static string KindName(WorkType kind)
    {
        return WorkTypeTexts.Of(kind).Text;
    }
}
