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

A source declares its own snake_case key, which starts with its publisher's key and an underscore, such as
`olx_uz_website`, and the key of the publisher that runs it.
