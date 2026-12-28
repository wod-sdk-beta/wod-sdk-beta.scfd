# WoD.Sdk.Beta.Be.Scfd.Collection.Testing

The test kit of the Collection family: fakes over the fetch and render seams, and the conformance suite every
`ISourceCollectionBroker` passes. No network, no browser, no store.

```csharp
var pages = new FakePageFetcher(clock)
    .Page(new Uri("https://www.example.uz/catalog/"), catalogHtml)
    .Page(new Uri("https://www.example.uz/ad/1"), adHtml);

public sealed class ExampleBrokerConformance : SourceCollectionBrokerConformance
{
    // supply Broker, CatalogRequest, ItemRequest, ItemUrl and AnswerEveryRead over the fakes
}
```

- `FakePageFetcher` answers each registered URL with its page, an unknown URL with a `404`, and records each request.
  It stamps each document with the `IUtcClock` it takes.
- `FakeBrowserRenderer` answers each registered URL with its rendered HTML, or every render with one failure.
- `BlockerOrigin` is a fetch transport over an origin in process: `Page` answers a URL, `Raise` gives it a sample blocker, and
  `Requests` lists what was asked. It opens no connection; an unknown URL is a `404`.
- `BlockerCase` reads one sample blocker from its folder: `expect.json` holds the kind as `blockers.md` names it, the outcome,
  the kind of check, whether the host pauses and the wait; `response.http` holds the raw answer, and the answer of the page a
  redirect names after a `###` line. A case without an answer names its `networkError` or `isRouteUnavailable` instead.
- `SourceCollectionBrokerConformance` checks the key, the request validation, a catalog page, an ad, and the mapping of
  `Gone`, `RobotsDisallowed`, `RateLimited` and `HttpError` to the kernel's error types and to a typed `SourceFailure`
  with its group. A category request of another registry's enums, or one beside a URL, must fail validation.
- `RetiredCategoryRequest` and `RetiredCategorySuccessorPage`: a registry that retired a category with a live successor
  names a request for it and the successor's first page; the read must land on that page, not the retired route. Both
  default to null, and the case then checks nothing.
- `ItemUrl` is the URL of the ad the fixtures answer: a gone ad named by that URL must fail `NotFound`, outcome `Gone`.

## Reader notes

- `FakePageFetcher` honours the request's destination policy and records every request; it applies no robots and no pace. A page with status `404` or `410` answers `Gone`, another non-success status `HttpError`.
- Derive one test class per broker over fixtures: a `FakePageFetcher` for a static broker, a gate and `FakeBrowserRenderer` for a rendered one. xUnit makes a new instance per case, so build the fakes per instance; `AnswerEveryRead` then changes only the case that calls it.
- `AnswerEveryRead(outcome, retryAfter)` answers every later read with one outcome; `retryAfter` is the host's wait for a rate limit.
- The key check: a content source key is lowercase snake_case within the key length.
