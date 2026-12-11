# WoD.Sdk.Beta.Be.Eca.Validation

Validate registry declarations through the backend SDK's `IValidator<T>`: publishers, content sources, category refs and a
registry's category declarations.
This file is the rule reference; the validators' XML docs carry only what each type is.

A host using dependency injection scans the rule assembly with
`AddFluentValidatorsFromAssemblies(typeof(ContentPublisherSpecValidator).Assembly)` and resolves `IValidator<T>` for
`ContentPublisherSpec`, `ContentSourceSpec` and `ContentSourceCategoryRefModel`. The scan skips the open generic
`ContentSourceCategoryRegistryValidator<TExternal, TInternal>`: a registry's unit test runs it on its own registry.

```csharp
ValidationError? error = publisherValidator.Validate(publisherSpec);
```

Every validator stops a member at its first failure. A passing spec is trusted as it is: the consumer owns storage and
registration, and nothing rewrites a declared value.

## Content publishers

| Member | Rule |
|---|---|
| `Key` | an `OrganizationKey`: lowercase snake_case, at most `OrganizationKey.MaxLength` (`MustBeAnOrganizationKey`: one failure, "Supply the organization key in lowercase snake_case.") |
| `Name` | at most `MaxNameLength`, no surrounding whitespace |
| `Description` | at most `MaxDescriptionLength`, no surrounding whitespace |
| `Logo` | an SVG (`LogoContentType`) of 1 to `MaxLogoSizeBytes` bytes |

## Content sources

| Member | Rule |
|---|---|
| `Key` | a `ContentSourceKey`: lowercase snake_case, at most `ContentSourceKey.MaxLength` (`MustBeAContentSourceKey`: one failure, "Supply the content source key in lowercase snake_case."); by convention the publisher's key and `_` first (`olx_uz_website`) |
| `ContentPublisherKey` | an `OrganizationKey`, checked as the publisher's `Key` is; registration files the source under that publisher |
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

The social media packages hold what a platform is: `WoD.Sdk.Beta.Be.Eca.SocialMedia.Abstractions` the enums, the allowed
pairs and each platform's host, address shape and handle pattern, and `WoD.Sdk.Beta.Be.Eca.SocialMedia.Validation` the rule
that an address is exactly its platform's (`MustBeAPlatformAddress`). The validation formats package
(`WoD.Sdk.Beta.Be.Validation.Formats`, bound for the SDK) holds the generic checks: trimmed text and the form of an http
address; each refusal message above is this package's own.

## Content source categories

A registry's categories are enums whose members carry their data as attributes
(`engineering/development/source-categories.md`).

| Validator | Checks |
|---|---|
| `ContentSourceCategoryRefModelValidator` | a ref: a `ContentSourceKey`, a defined layer, a non-empty key of at most 128 characters |
| `ContentSourceCategoryRegistryValidator<TExternal, TInternal>` | a registry's declarations: both enums' attributes; each message names the member and the attribute |

- the key is the name of a member of the registry's category enum for the layer, such as `RealEstateApartmentsSale`
- whether the layer's enum has the member is a lookup in the registry (`Enum.TryParse` in its broker), not a validation
- the declaration validator reports every offending member, not the first one
- a declaration-shape error never reaches it: the registry's `ContentSourceCategoryRegistry` constructor throws it
- a pass of the declaration validator says the attributes are whole and consistent; it does not say a route
  exists on the source's site

```csharp
var result = new ContentSourceCategoryRegistryValidator<OlxExternalCategoryType, OlxInternalCategoryType>()
    .Validate(OlxCategories.Current);
```

The eight rules of `ContentSourceCategoryRegistryValidator`:

| # | Part | Rule |
|---|---|---|
| 1 | external routes | every external member carries `[ContentSourceCategoryRoute]` |
| 2 | external routes | every route is a relative path (`ContentSourceCategoryPathParser.RelativePathOf` is not null) |
| 3 | external routes | routes are unique after normalisation (a trailing `/`, the query and the fragment do not count) |
| 4 | internal parents | a member is never its own parent and no parent chain loops, so every sub-category has exactly one parent and the tree is rooted |
| 5 | mappings | a parent (an internal member with children) carries no `[ContentSourceCategoryExternals]`; every internal leaf carries one naming at least one external |
| 6 | mappings | no external is named twice, within one list or across members |
| 7 | mappings | no mapped external nests under another mapped external (route prefix), which keeps a parent's routes free of another category's ads |
| 8 | mappings | every external leaf (an external no other external nests under) is covered by a mapped external at or above it |

Rules 6, 7 and 8 together cover every external leaf exactly once, chosen over "at least one" because the registry's
`InternalOf` gives an ad one internal category. A failure's property is `Routes`, `Parents` or `Mappings`, and its
error code names the rule (`ExternalRouteDeclared`, `ExternalRouteRelative`, `ExternalRouteUnique`, `InternalParentValid`,
`MappingLeafOnly`, `MappingExternalOnce`, `MappingExternalNotNested`, `MappingExternalLeafCovered`).
