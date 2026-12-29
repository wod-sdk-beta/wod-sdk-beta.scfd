using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Caex;

/// <summary>Collects the explicitly dated events in the public CAEx calendar.</summary>
public sealed class CaexSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the adapter's stable key.</summary>
    public const string AdapterKey = "caex-uz";

    internal const string Host = "caexuzbekistan.com";
    internal const string CalendarPath = "/events-calendar";

    /// <inheritdoc />
    public string Key => AdapterKey;

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;

    private static readonly LocalizedText Name = ScfdLocalizedText.Of("CAEx venue calendar",
        ru: "Календарь площадки CAEx",
        uz: "CAEx ko'rgazma maydoni taqvimi");

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Calendar rows supply venue dates, not exhibitor admission. Access is checked on each run.",
        ru: "Календарь даёт даты площадки, а не условия участия. Доступ проверяется при каждом запуске.",
        uz: "Taqvim ko'rgazma maydonidagi sanalarni beradi, ishtirok shartlarini emas. Kirish har bir ishga tushirishda tekshiriladi.");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = Name,
        Message = Message,
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [new(ContentSourceTexts.VenueCalendar, $"https://{Host}{CalendarPath}/", "und")
            { Key = "calendar", IsRestrictedToPath = false }];

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source) => new()
    {
        Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } }],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = ["enumerate"],
            [WorkType.PostPreviewCapture] = ["enumerate"],
            [WorkType.Sweep] = ["enumerate"],
        },
    };
}
