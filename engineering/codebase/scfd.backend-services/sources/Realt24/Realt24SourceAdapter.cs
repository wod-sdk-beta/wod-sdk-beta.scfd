using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Realt24;

/// <summary>Declares Realt24's public Tashkent apartment rent and sale catalogs.</summary>
public sealed class Realt24SourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the public Realt24 host.</summary>
    public const string Host = "realt24.uz";

    internal const string RentPath = "/toshkent/ijaraga-olmoq/kvartiralar/";
    internal const string SalePath = "/toshkent/sotib-olmoq/kvartiralar/";

    /// <summary>Holds the first page of the Tashkent apartment rent catalog.</summary>
    public const string RentCatalog = "https://" + Host + RentPath;

    /// <summary>Holds the first page of the Tashkent apartment sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + SalePath;

    /// <inheritdoc />
    public string Key => "realt24-uz";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;
    }

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Reads the public Tashkent apartment rent and sale catalogs and their ad details.",
        ru: "Читает открытые каталоги аренды и продажи квартир в Ташкенте и страницы объявлений.",
        uz: "Toshkentdagi kvartira ijarasi va sotuvining ochiq kataloglarini hamda e'lon sahifalarini o'qiydi.");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "Realt24",
            Message = Message,
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = Realt24SourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return
        [
            new(ContentSourceTexts.TashkentApartmentRentals, RentCatalog, "uz")
            {
                Key = "apartments-rent",
                IsRestrictedToPath = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new(ContentSourceTexts.TashkentApartmentSales, SaleCatalog, "uz")
            {
                Key = "apartments-sale",
                IsRestrictedToPath = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
        ];
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(5) };
        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = requirements },
            ],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate", "detail"],
                [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkType.Sweep] = ["enumerate", "detail"],
            },
        };
    }
}
