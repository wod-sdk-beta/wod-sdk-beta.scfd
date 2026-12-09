# WoW2.Sdk.Beta.Be.Scfd.Sources.Validation

Validate registry declarations through the backend SDK's `IValidator<T>`. The package includes the publisher and source
specification rules.

A host using dependency injection scans the rule assembly with
`AddFluentValidatorsFromAssemblies(typeof(PostPublisherSpecValidator).Assembly)` and resolves
`IValidator<PostPublisherSpec>` and `IValidator<PostSourceSpec>`.

```csharp
ValidationError? error = publisherValidator.Validate(publisherSpec);
```

Publisher declarations carry the logo's media type and bytes. The consumer owns storage and registration.

A source's address is validated strictly and never rewritten. A website takes any absolute http or https address in its exact
absolute form; every other type takes exactly its platform's address, and only a read method its type allows. The social
media package holds the type and read method enums, the allowed pairs and each platform's host, address shape and handle
pattern; a refused address is a failure on `Url` and a refused pair a failure on `ReadMethod`.

| `Type` | `Url`, exactly | `ReadMethod` allowed |
|---|---|---|
| `Web` | any absolute http or https address | `Page`, `Sitemap`, `Feed`, `Api` |
| `Telegram` | `https://t.me/{channel}` | `Page` |
| `Instagram` | `https://www.instagram.com/{account}/` | `Api` |
| `X` | `https://x.com/{handle}` | `Page` |
| `Facebook` | `https://www.facebook.com/{username}` | `Page` |
| `WhatsApp` | `https://www.whatsapp.com/channel/{id}` | `Page` |
| `YouTube` | `https://www.youtube.com/@{handle}` | `Page` |
| `Threads` | `https://www.threads.com/@{handle}` | `Page` |
| `TikTok` | `https://www.tiktok.com/@{handle}` | `Page` |

A source declares its own snake_case key, which starts with its publisher's key and an underscore, such as
`olx_uz_website`, and the key of the publisher that runs it.
