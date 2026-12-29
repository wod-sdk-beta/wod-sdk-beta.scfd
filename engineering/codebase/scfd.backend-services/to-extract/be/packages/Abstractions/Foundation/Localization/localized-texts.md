# Localized texts

*Last updated: 2026-12-29*

> A text a package declares for people carries its languages where it is declared, and the API answers one of them in the same field.

An error's sentence is an [`ErrorText`](../Errors/errors.md). `LocalizedText` is for every other text a person reads in an answer: a
label, a description, a title. It has no key and no arguments; the field it stands in says what it is.

```csharp
public static readonly LocalizedText Teas = new("Teas", new Dictionary<string, string> { ["ru"] = "Чаи", ["uz"] = "Choylar" });

public LocalizedText Label { get; init; }      // a plain string converts: Label = "Teas"
```

| Piece | Target | What it does |
|---|---|---|
| `LocalizedText` | the kernel's `src/Abstractions/Foundation/Localization/` | the default text and its translations; `In(culture)` picks one |
| `LocalizedJson` | the same folder | a JSON document with texts inside, such as a schema's titles, built for one reader |
| `LocalizedTextJsonConverter`, `LocalizedJsonConverter` | the same folder | without a reader they write the default text |
| `AddReaderLanguage()` | the runtime's `src/Web/Localization/` | controllers write each text in the request's language |
| `UseReaderLanguage()` | the same folder | names the answer's language and makes it vary by `Accept-Language` |
| `HttpContext.ReaderCulture()` | the same folder | the culture, for a query that reads translations from a store |
| `TextChecks` | `src/Testing/Texts/` | length and whitespace in every language; `Languages` lists the missing ones |

## The declaration

- a language is named by form, `ru`, `uz` or `uz-Cyrl`; a wrong form or a blank translation throws when the text is declared
- a reader gets the nearest language of the culture (`ru-KZ` reads `ru`, `uz-Cyrl` reads `uz`), else the default text
- the default text is what logs, stored rows, prompts and sort orders use: `Text`, also returned by `ToString()`
- two texts are equal when the default text and every translation are

## The answer

- the wire form is one plain string, so a field that turns from `string` into `LocalizedText` keeps its contract, and a client reads it back as the text it was sent
- the language is chosen while the controller writes its answer, after any cache or stored snapshot of the model; these hold the default text alone, because the type's own converter knows no reader
- the request's culture is the one [error translation](../Errors/errors.md) picks, with its switch, languages and fallback. There is no second setting
- a hub, a job or a client serializes with its own options and gets the default text

## Caches

- an ETag is the hash of the body, so an answer in another language never matches it; `Vary: Accept-Language` says the same to a shared cache, on a `304` too
- `Content-Language` names the nearest supported language; a replayed answer keeps the one it was stored with
- an answer that is no JSON, and a host with translation off, get neither header

## A declared text or a table

| The text | Lives in |
|---|---|
| a package declares it and the answer is built from the declaration | the declaration, as `LocalizedText` |
| it belongs to a stored row | a table per owner: `(owner, language, text)` with a foreign key; the row keeps the default text |

One table per owner, not one key-value table for all: a deleted owner takes its texts along, each text keeps its owner's limits, and
a read joins one small table.

## At the move

- `AddReaderLanguage` folds into the runtime's `AddErrorTranslation`, and `IErrorTranslationService.ResolveCulture` gets a name that is not about errors
- the kernel's own `Localization` namespace has no such type; `ErrorText` could then hold a `LocalizedText`
- the OpenAPI document needs no transformer while a host's response schemas are opaque; one that lists members must show both types as `string` and any JSON
