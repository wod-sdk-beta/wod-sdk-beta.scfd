# WoW2.Sdk.Beta.Be.Scfd.Sources.Validation

Validate registry declarations through the backend SDK's `IValidator<T>`: publishers, post sources and category refs.
This file is the rule reference; the validators' XML docs carry only what each type is.

A host using dependency injection scans the rule assembly with
`AddFluentValidatorsFromAssemblies(typeof(PostPublisherSpecValidator).Assembly)` and resolves `IValidator<T>` for
`PostPublisherSpec`, `PostSourceSpec` and `PostSourceCategoryRef`.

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

A registry's categories are enums, declared in C# and checked by the registry's own unit tests, not by validators
(`engineering/development/source-categories.md`). Only a reference to one category is validated.

| Validator | Checks |
|---|---|
| `PostSourceCategoryRefValidator` | a ref: a post source key, a defined layer, a non-empty key of at most 128 characters |

- the key is the name of a member of the registry's category enum for the layer, such as `RealEstateApartmentsSale`
- whether the layer's enum has the member is a lookup in the registry (`Enum.TryParse` in its broker), not a validation
