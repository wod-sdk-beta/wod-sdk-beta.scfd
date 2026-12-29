using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;

/// <summary>Describes what the reader bound to a source can do, without making a source request.</summary>
/// <param name="readers">Which reader serves each source.</param>
public sealed class ContentSourceCapabilitiesResolver(SourceReaders readers)
{
    private static readonly LocalizedText NoAdapterName = ScfdLocalizedText.Of("No installed adapter",
        ru: "Адаптер не установлен", uz: "Adapter o'rnatilmagan");

    private static readonly LocalizedText NoAdapter = ScfdLocalizedText.Of("This runtime has no adapter for this content source family.",
        ru: "На этом сервере нет адаптера для источников такого вида.", uz: "Bu serverda bunday manbalar uchun adapter yo'q.");

    private static readonly LocalizedText CheckedDuringExecution = ScfdLocalizedText.Of("Remote access is checked during execution.",
        ru: "Доступ к сайту проверяется во время работы.", uz: "Saytga kirish ish paytida tekshiriladi.");

    private static readonly LocalizedText UrlGuidance = ScfdLocalizedText.Of("Use a URL on the registered content source host, including its filters.",
        ru: "Укажите адрес на сайте этого источника вместе с фильтрами.", uz: "Shu manba saytidagi manzilni filtrlari bilan birga kiriting.");

    /// <summary>Returns safe local capabilities for an already-authorized source.</summary>
    public ContentSourceCapabilitiesModel Describe(ContentSourceModel source)
    {
        ISourceAdapter? adapter = readers.Of(source);
        ContentSourceConfigurationModel configuration = adapter is IContentSourceConfigurationProvider provider
            ? provider.DescribeConfiguration(source)
            : new()
            {
                DisplayName = adapter?.Key ?? NoAdapterName,
                ReadinessType = adapter is null ? ContentSourceReadinessType.Unavailable : ContentSourceReadinessType.Ready,
                Message = adapter is null ? NoAdapter : CheckedDuringExecution,
                ScopeSchema = ContentSourceScopeSchemas.WebUrl(UrlGuidance, false),
            };
        return new()
        {
            ContentSourceId = source.Id,
            AdapterKey = adapter?.Key,
            WorkTypes = adapter?.Describe(source).Plans.Where(plan => plan.Value.Count > 0).Select(plan => plan.Key).Order().ToArray() ?? [],
            Configuration = configuration,
        };
    }
}
