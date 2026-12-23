# WoD.Sdk.Beta.Be.Scfd.Sources.Olx

OLX Uzbekistan for the Sources family: the collection broker, the capture reader, the URL rules and the categories.
It references no SCFD package. A reader only parses; a broker does I/O only through `IPageFetcher`, `IFetchHostGate` or a
collector, never through its own HttpClient.

## Collection broker

```csharp
services.AddSourceCollection(fetch => fetch.UserAgent = "Haven/1.0 (+https://example.org/bot)")
    .AddOlxSourceCollectionBroker();

// in a product's own class
public sealed class SaleReader(ISourceCollectionBroker<OlxGetAllRequest> olx)
{
    public Task<Result<SourceCollectionPage>> ReadAsync(string? cursor, CancellationToken cancellationToken) =>
        olx.GetAllAsync(new OlxGetAllRequest
        {
            ExternalCategory = OlxExternalCategoryType.RealEstateApartmentsSale, Region = "tashkent", Cursor = cursor,
        }, cancellationToken);

    public Task<Result<SourceCollectionItem>> ReadAdAsync(Uri url, CancellationToken cancellationToken) =>
        olx.GetByIdAsync(new SourceGetByIdRequest { Url = url }, cancellationToken);
}
```

- A catalog is read by an external category (OLX.uz's own, `OlxExternalCategoryType`) or an internal one
  (`OlxInternalCategoryType`, which walks the routes of every OLX category it covers), set as the enum member itself, with an
  optional region slug, or by a saved URL, which carries its own filters. A retired external reads the routes
  of its live successors (`CurrentOf`); one with no live successor reads nothing and fails as a request with no catalog route. `Query` is refused. A deal is an internal category, such as
  `RealEstateApartmentsRental`.
- A category is read at its plain address, which OLX lists by refresh time, newest first, with promoted ads between.
- OLX's `robots.txt` (read 2026-12-23) disallows a query that holds `search[`, `reason=` or `ad_reason`. A saved URL with such a
  filter is sent as it is, and the fetch refuses it by the live file: the read fails `Forbidden` with `RobotsDisallowed`.
- An ad is read by URL only: an OLX ad id alone names no page, so a request by id fails validation. A gone ad fails
  `NotFound`.
- Only a real-estate ad is placed in an external category, from the category path its page publishes, and in the internal
  category that covers it; every other ad has none, because the reader publishes a path for real estate only.
- `AddOlxSourceCollectionBroker` registers the reader, its challenge detector and the broker under the key `olx_uz_website`
  and as `ISourceCollectionBroker<OlxGetAllRequest>`; a second call adds nothing.
- A long-term apartment rental with no photo or no price is a failed parse, `UnexpectedContent`.
- Requests to the host are at least 2 seconds apart, and the broker saves nothing.

## Reader

```csharp
var reader = new OlxCaptureReader();

// document: a FetchedDocument of a public OLX catalog or ad page the caller fetched
Result<CaptureReadResult> read = await reader.ReadAsync(document);

// the kernel enum readers of WoD.Sdk.Beta.Be.Foundation.Enums
IReadOnlyList<OlxExternalCategoryType> now = EnumRetirements<OlxExternalCategoryType>.CurrentOf(OlxExternalCategoryType.RealEstateApartmentsSale); // itself while live
IReadOnlyList<string> routes = EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.RoutesOf(OlxInternalCategoryType.RealEstate); // the 17 OLX routes of its leaves
OlxInternalCategoryType? leaf = EnumRouteMap<OlxExternalCategoryType, OlxInternalCategoryType>.CurrentTargetOf(OlxExternalCategoryType.RealEstateApartmentsLongTermRentRooms); // RealEstateApartmentsRental
```

- `OlxCaptureReader` reads a catalog page into ad and next-page URLs and an ad page into a `Capture`, reads whether an
  ad is still available and detects OLX's access challenge.
- `OlxUrls.IsHost` answers whether a host is OLX Uzbekistan's.
- `OlxSourceFields` names the native field schema `olx.ad.v1` and gives its JSON Schema.
- `OlxExternalCategoryType` is an enum with one member per category of OLX.uz's own tree (917), each carrying its route as
  `[EnumRoute]` in the canonical format (`ContentSourceCategoryConstants.RoutePattern`), and `OlxInternalCategoryType` one per internal category (83, in two levels: a top category and its leaves, the deal part of the leaf; `Giveaways` and `Barter` are childless tops that carry their externals themselves), carrying its English name as
  `[EnumDisplayName]`, its parent as `[Parent]` and, on a leaf, the OLX categories it covers as `[MapsFrom]`; the kernel enum readers (`EnumRoutes`, `EnumTree`, `EnumMap`, `EnumRetirements`,
  `EnumRouteMap`) give the lookups. A member is the reference to a category: `OlxGetAllRequest` and the ad's
  `SourceCollectionItem<OlxExternalCategoryType, OlxInternalCategoryType>` carry members. A test runs the declaration validator over them.

## Declaration

`OlxContentPackage.Declaration` declares OLX.uz as data: the organization and brand `olx_uz`, the publisher `olx_uz` derived from them, and the source `olx_uz_website` (name `OLX`, `https://www.olx.uz/`, platform `Other`, read method `Page`), with the logo embedded (`Declarations/olx_uz.svg`). `AddOlxContentPackage` registers it as one `ContentPackageDeclaration` of the set a consumer resolves; a second call adds nothing. The package's tests run the combined checks of `Eca.Testing`.

```bash
dotnet add package WoD.Sdk.Beta.Be.Scfd.Sources.Olx --prerelease
```
