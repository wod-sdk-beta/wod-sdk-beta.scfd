using System.Text.Json;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents the saved post reading and fields for a processor.</summary>
/// <param name="ContentSource">The source and its processing policy.</param>
/// <param name="PostId">The post associated with this reading.</param>
/// <param name="LinkId">The source link.</param>
/// <param name="CaptureId">The captured material that produced the reading.</param>
/// <param name="Title">The saved title.</param>
/// <param name="Text">The saved description or text.</param>
/// <param name="Language">The language inferred for the saved reading.</param>
/// <param name="Extras">The saved source extras.</param>
/// <param name="Model">The optional model route for this processor.</param>
/// <param name="Trace">The operation recorder for the worker claim.</param>
/// <param name="PromptVersion">The prompt version frozen in the run's stage settings.</param>
public sealed record CaptureProcessInput(
    ContentSourceModel ContentSource,
    Guid PostId,
    Guid LinkId,
    Guid CaptureId,
    string? Title,
    string? Text,
    PostLanguage? Language,
    IReadOnlyDictionary<string, JsonElement> Extras,
    string? Model,
    ICaptureProcessTrace Trace,
    int? PromptVersion = null);
