namespace Scfd.Collection.Tests.Unit.Olx;

/// <summary>The OLX pages the broker tests read.</summary>
internal static class OlxPages
{
    internal static readonly Uri SaleInTashkent = new("https://www.olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/");
    internal static readonly Uri Sale = new("https://www.olx.uz/nedvizhimost/kvartiry/prodazha/");
    internal static readonly Uri Ad = new("https://www.olx.uz/d/obyavlenie/kvartira-IDAb12.html");

    internal const string Catalog =
        """
        <div data-testid="listing-grid">
          <a href="/d/obyavlenie/kvartira-IDAb12.html">Flat</a>
          <a href="/d/obyavlenie/dom-IDCd34.html">House</a>
        </div>
        """;

    /// <summary>An ad page with the given category link (or none), a photo and a price unless left out.</summary>
    internal static string AdPage(
        string? category = null,
        bool photo = true,
        bool price = true)
    {
        return "<html lang='ru'><div data-testid='offer_title'><h4>Flat</h4></div>"
            + (category is null
                ? string.Empty
                : $"<nav data-testid='breadcrumbs'><a href='{category}'>Category</a></nav>")
            + (photo ? "<img data-testid='swiper-image' src='https://frankfurt.apollo.olxcdn.com/v1/files/a/image'>" : string.Empty)
            + (price ? "<div data-testid='ad-price-container'><h3>700 USD</h3></div>" : string.Empty)
            + "</html>";
    }
}
