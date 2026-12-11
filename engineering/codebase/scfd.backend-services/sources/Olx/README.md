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
            Category = OlxExternalCategoryType.RealEstateApartmentsSale.ToRef(), Region = "tashkent", Cursor = cursor,
        }, cancellationToken);

    public Task<Result<SourceCollectionItem>> ReadAdAsync(Uri url, CancellationToken cancellationToken) =>
        olx.GetByIdAsync(new SourceGetByIdRequest { Url = url }, cancellationToken);
}
```

- A catalog is read by an external category (OLX.uz's own, `OlxExternalCategoryType`) or an internal one
  (`OlxInternalCategoryType`, which walks the routes of every OLX category it covers), newest first, with an optional region
  slug, or by a saved URL, which carries its own filters. `Query` is refused. A deal is an internal category, such as
  `RealEstateApartmentsRental`.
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

ContentSourceCategoryRegistry<OlxExternalCategoryType, OlxInternalCategoryType> categories = OlxCategories.Current;

ContentSourceCategoryRefModel sale = OlxExternalCategoryType.RealEstateApartmentsSale.ToRef(); // key: RealEstateApartmentsSale
IReadOnlyList<string> routes = categories.RoutesFor(OlxInternalCategoryType.RealEstateApartments); // 4 OLX routes
OlxInternalCategoryType? leaf = categories.InternalOf(OlxExternalCategoryType.RealEstateApartmentsLongTermRentRooms); // RealEstateApartmentsRental
```

- `OlxCaptureReader` reads a catalog page into ad and next-page URLs and an ad page into a `Capture`, reads whether an
  ad is still available and detects OLX's access challenge.
- `OlxUrls.IsHost` answers whether a host is OLX Uzbekistan's.
- `OlxSourceFields` names the native field schema `olx.ad.v1` and gives its JSON Schema.
- `OlxExternalCategoryType` is an enum with one member per category of OLX.uz's own tree (917), each carrying its route as
  `[ContentSourceCategoryRoute]`, and `OlxInternalCategoryType` one per internal category (89), carrying its parent as
  `[ContentSourceCategoryParent]` and, on a leaf, the OLX categories it covers as `[ContentSourceCategoryExternals]`; `OlxCategories.Current` holds
  the lookups, and `ToRef()` makes the `ContentSourceCategoryRefModel` of a member (source `olx_uz_website`, the layer and the
  member's name as key). A test runs the declaration validator over them.

```bash
dotnet add package WoD.Sdk.Beta.Be.Scfd.Sources.Olx --prerelease
```
