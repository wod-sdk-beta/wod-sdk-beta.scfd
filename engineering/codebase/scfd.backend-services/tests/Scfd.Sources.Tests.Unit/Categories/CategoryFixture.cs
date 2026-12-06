using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Builds a small OLX-shaped fixture: apartments split by deal, a daily-rent branch dealt as a whole, land
/// split by deal, and an excluded jobs branch.</summary>
internal static class CategoryFixture
{
    public const string Source = "olx-uz";

    public static readonly Uri BaseUrl = new("https://www.olx.uz/");

    public static SourceCategoryTree External()
    {
        return SourceCategoryTree.Load(BaseUrl,
        [
            Node("real-estate", "1", "/nedvizhimost/"),
            Node("real-estate/apartments", "2", "/nedvizhimost/kvartiry/"),
            Node("real-estate/apartments/long-term-rent", "3", "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/"),
            Node("real-estate/apartments/daily-rent", "4", "/nedvizhimost/kvartiry/arenda-posutochno/"),
            Node("real-estate/apartments/sale", "5", "/nedvizhimost/kvartiry/prodazha/"),
            Node("real-estate/apartments/exchange", "6", "/nedvizhimost/kvartiry/obmen/"),
            Node("real-estate/daily-rent", "7", "/nedvizhimost/posutochno_pochasovo/"),
            Node("real-estate/daily-rent/houses", "8", "/nedvizhimost/posutochno_pochasovo/doma/"),
            Node("real-estate/daily-rent/hostels", "9", "/nedvizhimost/posutochno_pochasovo/hostely/"),
            Node("real-estate/land", "10", "/nedvizhimost/zemlja/"),
            Node("real-estate/land/sale", "11", "/nedvizhimost/zemlja/prodazha/"),
            Node("real-estate/land/rent", "12", "/nedvizhimost/zemlja/arenda/"),
            Node("jobs", "13", "/rabota/"),
            Node("jobs/drivers", "14", "/rabota/voditeli/"),
        ]);
    }

    public static InternalCategoryNode[] InternalNodes()
    {
        return
        [
            Internal("real-estate"),
            Internal("real-estate/apartments", "real-estate/apartments"),
            Internal("real-estate/daily-rent", "real-estate/daily-rent"),
            Internal("real-estate/land", "real-estate/land"),
        ];
    }

    public static Dictionary<string, SourceDeal> Deals()
    {
        return new Dictionary<string, SourceDeal>
        {
            ["real-estate/apartments/long-term-rent"] = SourceDeal.Rent,
            ["real-estate/apartments/daily-rent"] = SourceDeal.Daily,
            ["real-estate/apartments/sale"] = SourceDeal.Sale,
            ["real-estate/apartments/exchange"] = SourceDeal.Exchange,
            ["real-estate/daily-rent"] = SourceDeal.Daily,
            ["real-estate/land/sale"] = SourceDeal.Sale,
            ["real-estate/land/rent"] = SourceDeal.Rent,
        };
    }

    public static string[] Excluded()
    {
        return ["jobs"];
    }

    public static SourceCategoryMap Map()
    {
        return SourceCategoryMap.Build(External(), CategoryTree<InternalCategoryNode>.Load(InternalNodes()), Deals(), Excluded());
    }

    public static SourceCategoryNode Node(string key, string nativeId, string route)
    {
        return new SourceCategoryNode
        {
            Key = key,
            NativeId = nativeId,
            Labels = new Dictionary<string, string> { ["uz"] = key, ["ru"] = key },
            Route = route,
            IsInPicker = true,
        };
    }

    public static InternalCategoryNode Internal(string key, params string[] merges)
    {
        return new InternalCategoryNode
        {
            Key = key,
            Labels = new Dictionary<string, string> { ["en"] = key, ["uz"] = key, ["ru"] = key },
            Merges = merges,
        };
    }
}
