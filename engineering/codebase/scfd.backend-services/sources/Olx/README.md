# WoW2.Sdk.Beta.Be.Scfd.Sources.Olx

OLX Uzbekistan for the Sources family: the collection broker, the capture reader, the URL rules and the category tree.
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
            Category = OlxExternalCategories.RealEstate.Apartments.Sale, Region = "tashkent", Cursor = cursor,
        }, cancellationToken);

    public Task<Result<SourceCollectionItem>> ReadAdAsync(Uri url, CancellationToken cancellationToken) =>
        olx.GetByIdAsync(new SourceGetByIdRequest { Url = url }, cancellationToken);
}
```

- A catalog is read by a category of OLX.uz's own tree, newest first, with an optional region slug, or by a saved URL,
  which carries its own filters. `Query`, `Deals` and internal categories are refused.
- An ad is read by URL only; a request by id fails validation. A gone ad fails `NotFound`.
- A long-term apartment rental with no photo or no price is a failed parse, `UnexpectedContent`.
- Requests to the host are at least 2 seconds apart, and the broker saves nothing.

## Reader

```csharp
var reader = new OlxCaptureReader();

// document: a FetchedDocument of a public OLX catalog or ad page the caller fetched
Result<CaptureReadResult> read = await reader.ReadAsync(document);

ExternalCategoryTree categories = OlxCategoryTrees.External;

PostSourceCategoryRef sale = OlxExternalCategories.RealEstate.Apartments.Sale; // real-estate/apartments/sale
```

- `OlxCaptureReader` reads a catalog page into ad and next-page URLs and an ad page into a `Capture`, reads whether an
  ad is still available and detects OLX's access challenge.
- `OlxUrls.IsHost` answers whether a host is OLX Uzbekistan's.
- `OlxSourceFields` names the native field schema `olx.ad.v1` and gives its JSON Schema.
- `OlxCategoryTrees.External` is OLX.uz's own category tree.
- `OlxExternalCategories` holds one constant per node of that tree, nested as the tree nests: a node with children is
  itself a value (`RealEstate.Apartments`). Each is an `OlxExternalCategory`, a `PostSourceCategoryRef` of source `olx_uz_website`,
  layer external. They are declared in `OlxExternalCategories.cs` and kept in step with the specs by a test.

```bash
dotnet add package WoW2.Sdk.Beta.Be.Scfd.Sources.Olx --prerelease
```
