# WoW2.Sdk.Beta.Be.Scfd.Sources.Validation

Validate registry declarations through the backend SDK's `IValidator<T>`. The package includes the publisher
specification rules and their default adapter.

```csharp
ValidationError? error = PostPublisherSpecValidator.Default.Validate(publisherSpec);
```

Publisher declarations carry the logo's media type and bytes. The consumer owns storage and registration.

A host using dependency injection can scan the rule assembly with
`AddFluentValidatorsFromAssemblies(typeof(PostPublisherSpecValidator).Assembly)` and resolve
`IValidator<PostPublisherSpec>`.
