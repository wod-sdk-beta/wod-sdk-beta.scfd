# WoW2.Sdk.Beta.Be.Scfd.Sources.Testing

The test kit of the Sources family: fakes over the fetch and render seams, and the conformance suite every
`ISourceCollectionBroker` passes. No network, no browser, no store.

```csharp
var pages = new FakePageFetcher()
    .Page(new Uri("https://www.example.uz/catalog/"), catalogHtml)
    .Page(new Uri("https://www.example.uz/ad/1"), adHtml);

public sealed class ExampleBrokerConformance : SourceCollectionBrokerConformance
{
    // supply Broker, CatalogRequest, ItemRequest, ItemUrl and AnswerEveryRead over the fakes
}
```

- `FakePageFetcher` answers each registered URL with its page, an unknown URL with a `404`, and records each request.
- `FakeBrowserRenderer` answers each registered URL with its rendered HTML, or every render with one failure.
- `SourceCollectionBrokerConformance` checks the key, the request validation, a catalog page, an ad, and the mapping of
  `Gone`, `RobotsDisallowed`, `RateLimited` and `HttpError` to the kernel's error types and to a typed `SourceFailure`
  with its group.
- `ItemUrl` is the URL of the ad the fixtures answer: a gone ad named by that URL must fail `NotFound`, outcome `Gone`.
