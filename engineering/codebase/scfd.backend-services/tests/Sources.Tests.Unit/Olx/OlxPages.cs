namespace Sources.Tests.Unit.Olx;

/// <summary>The OLX pages the broker tests read.</summary>
internal static class OlxPages
{
    internal static readonly Uri SaleInTashkent = new("https://www.olx.uz/nedvizhimost/kvartiry/prodazha/tashkent/?search%5Border%5D=created_at%3Adesc");
    internal static readonly Uri Sale = new("https://www.olx.uz/nedvizhimost/kvartiry/prodazha/?search%5Border%5D=created_at%3Adesc");
    internal static readonly Uri Ad = new("https://www.olx.uz/d/obyavlenie/kvartira-IDAb12.html");

    internal const string Catalog =
        """
        <div data-testid="listing-grid">
          <a href="/d/obyavlenie/kvartira-IDAb12.html">Flat</a>
          <a href="/d/obyavlenie/dom-IDCd34.html">House</a>
        </div>
        """;

    /// <summary>An ad page that publishes the category link given, or none.</summary>
    internal static string AdPage(string? category = null) =>
        "<html lang='ru'><div data-testid='offer_title'><h4>Flat</h4></div>"
        + (category is null ? string.Empty : $"<nav data-testid='breadcrumbs'><a href='{category}'>Category</a></nav>")
        + "</html>";
}
