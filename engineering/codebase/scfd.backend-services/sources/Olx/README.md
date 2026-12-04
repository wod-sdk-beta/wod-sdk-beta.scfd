# WoW2.Sdk.Beta.Be.Sources.Olx

OLX Uzbekistan for the Sources family: the capture reader, the URL rules and the category tree. It references no SCFD
package and performs no network I/O; the caller fetches each page and hands it over.

```csharp
var reader = new OlxCaptureReader();

// document: a FetchedDocument of a public OLX catalog or ad page the caller fetched
Result<CaptureReadResult> read = await reader.ReadAsync(document);

SourceCategoryTree categories = OlxCategoryTrees.External;

SourceCategoryRef sale = OlxExternalCategories.RealEstate.Apartments.Sale; // real-estate/apartments/sale
```

- `OlxCaptureReader` reads a catalog page into ad and next-page URLs and an ad page into a `Capture`, reads whether an
  ad is still available and detects OLX's access challenge.
- `OlxUrls.IsHost` answers whether a host is OLX Uzbekistan's.
- `OlxSourceFields` names the native field schema `olx.ad.v1` and gives its JSON Schema.
- `OlxCategoryTrees.External` is OLX.uz's own category tree.
- `OlxExternalCategories` holds one constant per node of that tree, nested as the tree nests: a node with children is
  itself a value (`RealEstate.Apartments`). Each is an `OlxExternalCategory`, a `SourceCategoryRef` of source `olx-uz`,
  layer external. `tools/olx-categories.py` generates them from the data file.

```bash
dotnet add package WoW2.Sdk.Beta.Be.Sources.Olx --prerelease
```
