using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Produces a model-free summary of the fields the reader saved.</summary>
internal sealed class SavedReadingProcessor : ICaptureProcessor
{
    /// <inheritdoc />
    public string Key => ICaptureProcessor.DefaultKey;

    /// <inheritdoc />
    public LocalizedText Label { get; } = ScfdLocalizedText.Of("Saved reading", ru: "Сохранённые данные", uz: "Saqlangan ma'lumotlar");

    /// <inheritdoc />
    public bool IsAiRequired => false;

    /// <inheritdoc />
    public Task<CaptureProcessResult> ProcessAsync(CaptureProcessInput input, CancellationToken cancellationToken = default)
    {
        JsonElement? listing = input.Extras.TryGetValue("listing", out var facts) ? facts : null;
        var output = JsonSerializer.SerializeToElement(new
        {
            schema = Key, title = input.Title, listing,
            hasDescription = !string.IsNullOrWhiteSpace(input.Text),
        }, JsonOptionsConstants.Default);
        return Task.FromResult(new CaptureProcessResult(new StepResult { OutcomeType = FetchOutcomeType.Ok }, output));
    }
}
