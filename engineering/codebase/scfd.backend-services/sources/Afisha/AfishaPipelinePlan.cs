using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;

/// <summary>Declares the Afisha sections SCFD collects, with their limits and cadence.</summary>
public static class AfishaPipelinePlan
{
    /// <summary>Holds the target key of the fashion section.</summary>
    public const string Fashion = "fashion";

    /// <summary>Holds the target key of the exhibitions section.</summary>
    public const string Exhibitions = "exhibitions";

    /// <summary>Gets the plan.</summary>
    public static PipelinePlanDeclaration Declaration { get; } = new()
    {
        ContentSourceKey = new ContentSourceKey(AfishaContentPackage.SourceKey),
        Targets = [Target(Fashion, "Afisha · Fashion"), Target(Exhibitions, "Afisha · Exhibitions")],
    };

    /// <summary>Builds the target of a section, whose key is the section's own name on the site.</summary>
    private static PipelineTargetSpec Target(string section, string name)
    {
        return new()
        {
            Key = section,
            Name = name,
            Selection = new() { Section = section, Locale = AfishaUrls.CollectedLocale },
            Url = $"https://www.afisha.uz/{AfishaUrls.CollectedLocale}/{section}",
            Limits = new()
            {
                MaxPages = 5, MaxItems = 150, MaxRequests = 180, MaxBytes = 30_000_000, MaxDuration = TimeSpan.FromMinutes(10), MaxProbes = 100,
            },
            Operations =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "0 1,7,13,19 * * *" },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24) },
            ],
        };
    }
}
