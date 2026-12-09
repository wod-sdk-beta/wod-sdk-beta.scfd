# WoW2.Sdk.Beta.Be.Scfd.Sources.Validation

Validate registry declarations through the backend SDK's `IValidator<T>`: publishers, post sources, category refs and a
registry's category declarations.
This file is the rule reference; the validators' XML docs carry only what each type is.

A host using dependency injection scans the rule assembly with
`AddFluentValidatorsFromAssemblies(typeof(PostPublisherSpecValidator).Assembly)` and resolves `IValidator<T>` for
`PostPublisherSpec`, `PostSourceSpec` and `PostSourceCategoryRef`. The scan skips the open generic
`PostSourceCategoriesValidator<TExternal, TInternal>`: a registry's unit test runs it on its own registry.

```csharp
ValidationError? error = publisherValidator.Validate(publisherSpec);
```

Every validator stops a member at its first failure. A passing spec is trusted as it is: the consumer owns storage and
registration, and nothing rewrites a declared value.

## Post publishers

| Member | Rule |
|---|---|
| `Key` | lowercase snake_case, at most `PostPublisherConstants.MaxKeyLength` |
| `Name` | at most `MaxNameLength`, no surrounding whitespace |
| `Description` | at most `MaxDescriptionLength`, no surrounding whitespace |
| `Logo` | an SVG (`LogoContentType`) of 1 to `MaxLogoSizeBytes` bytes |

## Post sources

| Member | Rule |
|---|---|
| `Key` | lowercase snake_case, at most `PostSourceConstants.MaxKeyLength`; by convention the publisher's key and `_` first (`olx_uz_website`) |
| `PostPublisherKey` | a publisher key; registration files the source under that publisher |
| `Name` | at most `MaxNameLength`, no surrounding whitespace |
| `Url` | see below; every refusal is a failure on `Url` |
| `ReadMethod` | one its `Type` allows (table below); any other pair is a failure on `ReadMethod` |

An address is validated strictly and stored as declared:

- absolute `http` or `https`, at most `MaxUrlLength` characters
- in its exact absolute form: equal to its own `Uri.AbsoluteUri` -- a lowercase scheme and host, a root path, no
  default port, no unescaped character
- no fragment and no user information (`user:password@`)
- a website names its host by DNS name, never by an IPv4 or IPv6 literal
- every other type takes exactly its platform's address: no query, fragment or other segment

| `Type` | `Url`, exactly | `ReadMethod` allowed |
|---|---|---|
| `Web` | any address the rules above pass | `Page`, `Sitemap`, `Feed`, `Api` |
| `Telegram` | `https://t.me/{channel}` | `Page` |
| `Instagram` | `https://www.instagram.com/{account}/` | `Api` |
| `X` | `https://x.com/{handle}` | `Page` |
| `Facebook` | `https://www.facebook.com/{username}` | `Page` |
| `WhatsApp` | `https://www.whatsapp.com/channel/{id}` | `Page` |
| `YouTube` | `https://www.youtube.com/@{handle}` | `Page` |
| `Threads` | `https://www.threads.com/@{handle}` | `Page` |
| `TikTok` | `https://www.tiktok.com/@{handle}` | `Page` |

The social media packages hold what a platform is: `WoW2.Sdk.Beta.Be.SocialMedia.Abstractions` the enums, the allowed
pairs and each platform's host, address shape and handle pattern, and `WoW2.Sdk.Beta.Be.SocialMedia.Validation` the rule
that an address is exactly its platform's (`MustBeAPlatformAddress`). The validation formats package
(`WoW2.Sdk.Beta.Be.Validation.Formats`, bound for the SDK) holds the generic checks: trimmed text and the form of an http
address; each refusal message above is this package's own.

## Post source categories

A registry's categories are enums, declared in C# with their data and a mapper
(`engineering/development/source-categories.md`).

| Validator | Checks |
|---|---|
| `PostSourceCategoryRefValidator` | a ref: a post source key, a defined layer, a non-empty key of at most 128 characters |
| `PostSourceCategoriesValidator<TExternal, TInternal>` | a registry's declarations: both enums' pairing with their data, and the mapper; each message names the member |

- the key is the name of a member of the registry's category enum for the layer, such as `RealEstateApartmentsSale`
- whether the layer's enum has the member is a lookup in the registry (`Enum.TryParse` in its broker), not a validation
- the declaration validator reports every offending member, not the first one
- a pass of the declaration validator says the rows and the mapper are whole and consistent; it does not say a route
  exists on the source's site

```csharp
var result = new PostSourceCategoriesValidator<OlxExternalCategoryType, OlxInternalCategoryType>()
    .Validate(OlxCategories.Current);
```

The nine rules of `PostSourceCategoriesValidator`:

| # | Part | Rule |
|---|---|---|
| 1 | external members | every member of the external enum is declared exactly once, and no row names a value that is not a member |
| 2 | external routes | every route is a relative path (`CategoryRoute.RelativePathOf` is not null) |
| 3 | external routes | routes are unique after normalisation (a trailing `/`, the query and the fragment do not count) |
| 4 | internal members | every member of the internal enum is declared exactly once, and no row names a value that is not a member |
| 5 | internal parents | a parent is a declared member, never the member itself, and no parent chain loops, so every sub-category has exactly one parent and the tree is rooted |
| 6 | mapper | a parent (an internal member with children) maps nothing; every internal leaf maps at least one declared external |
| 7 | mapper | no external is mapped twice, by two leaves or twice by one |
| 8 | mapper | no mapped external nests under another mapped external (route prefix), which keeps a parent's routes free of another category's ads |
| 9 | mapper | every external leaf (an external no other external nests under) is covered by a mapped external at or above it |

Rules 7, 8 and 9 together cover every external leaf exactly once, chosen over "at least one" because the registry's
`InternalOf` gives an ad one internal category. A failure's property is `Externals`, `Internals` or `Mapper`, and its
error code names the rule (`ExternalDeclaredOnce`, `ExternalRouteRelative`, `ExternalRouteUnique`, `InternalDeclaredOnce`,
`InternalParentValid`, `MapperLeafOnly`, `MapperExternalOnce`, `MapperExternalNotNested`, `MapperExternalLeafCovered`).
