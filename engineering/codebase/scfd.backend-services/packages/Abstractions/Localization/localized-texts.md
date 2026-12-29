# Texts in the reader's language

*Last updated: 2026-12-29*

> A label or description the API answers is in the caller's language, in the same field as before. This says where each text lives and how to add one.

The mechanism is generic and staged: [localized texts](../../../to-extract/be/packages/Abstractions/Foundation/Localization/localized-texts.md).
SCFD adds `ScfdLocalizedText.Of`, which takes the three languages as parameters, so a text without one of them does not compile.
Error sentences follow [errors](../Errors/errors.md).

## Where a text comes from

| Text | Source | Read by |
|---|---|---|
| section, facet, filter and processor labels, an adapter's descriptive name and readiness message, schema titles and descriptions | the adapter's or processor's declaration | capabilities, source overviews, posts, processed posts, stages |
| filter and value names every source shares | `ContentSourceFilterTexts`, `ContentSourceTexts` | the same |
| a publisher's description | the brand its package declares; the sync stores the translations in `scfd.content_publisher_texts` | the publisher list |
| a taxonomy node's label | the taxonomy migration, in `scfd.taxonomy_node_labels` | processed posts, subjects |

- **a label is never an identity**: beside each one stands its key (`publisherCategoryKey`, `primaryDomain`, an option's `value`), and a client joins, filters and picks icons by it
- **not translated**: names of brands, publishers, sources, pipelines, tenants and subscriptions, and what a source itself wrote
- the row of an owner keeps English; the text tables hold the other languages. Prompts read `taxonomy_nodes.label` alone, so a translation never changes a prompt or its hash
- logs, stored rows, the run hub and the .NET clients get English

## Declare a text

```csharp
["fashion"] = ScfdLocalizedText.Of("Fashion", ru: "Мода", uz: "Moda"),
```

- the English text is the one stored and compared: changing it changes a filter's or a section's stored name
- a package that does not reference `Scfd.Abstractions` writes `new LocalizedText(text, translations)`
- a schema with texts is a `LocalizedJson` that builds the document for one culture; its keys, types and order never depend on the reader
- Uzbek is Latin with the plain apostrophe. `uz-Cyrl` readers get the Latin text until a row or a declaration has `uz-Cyrl`

## Add a language

1. Add it to `ScfdLanguageConstants` and to `ScfdLocalizedText.Of`: the build lists every declaration that lacks it.
2. Add its rows to the taxonomy migration. The tables take any language by form, so their schema stays.
3. `PackageTextTests`, `TaxonomySeedTests` and `ReaderLanguageTests` say what is missing.

## What the tests hold

| Test | Holds |
|---|---|
| `PackageTextTests` (adapters) | every text an adapter, a package or a processor declares exists in every language; a schema differs by language in its texts only |
| `TaxonomySeedTests` | every node has a Russian and an Uzbek label |
| `ContentPublisherTextSyncTests` | the store follows the declaration: added, changed, dropped |
| `TaxonomyPromptTests` | translations leave the tagging prompt and its hash as they are |
| `ReaderLanguageTests` (E2E) | each group of texts over HTTP by `Accept-Language`, `Vary`, `Content-Language` and the ETag |
