# Real-estate listing search

`Scfd.RealEstate.Api` serves listing search as a separate process over the SCFD database. Each route fixes the
property category. The host shares SCFD's caller scope, ranked reads and saved pages. Each hit has an original
URL and listing facts from the native projection and current validated extraction. The collector exposes
source discovery and full post reads.

## Ranking

- The weighted PostgreSQL full-text index uses titles, English titles when present, places, type, domain,
  topics and a bounded excerpt from the source caption or body. The `simple` dictionary keeps the source language.
- The embedding also uses the existing tagging summary when present. Fields such as IDs, counters, media and
  contact records stay outside the projection. The existing phone scrub applies before a provider call.
- `text` is the default. With no `searchText`, it browses matching listings by newest publication first unless a
  date filter sets the sort. Full-text search retrieves word matches. An exact title scores 1. Other results combine
  the share of query terms matched, a phrase boost and weighted proximity. Text search makes no provider calls.
- `vector` sorts current embeddings by cosine similarity, with a 0.35 minimum. It requires a configured provider
  and current vectors to produce hits. The query embedding comes from the same model as the stored vectors.
- `ai` reranks a shortlist of up to twice the initial page size, with a minimum shortlist capacity of 64.
  The shortlist combines keyword and available vector ranks by reciprocal rank. The response indicates when
  ranking was limited to a shortlist. Haiku scores every candidate against a fixed relevance rubric in batches
  of 32. Batches share the first successful model and prompt version and run up to four at once after the first.
  Zero-score candidates are dropped, and ties preserve the retrieval order.
- Each hit carries its rank and closeness on a 0–1 scale. Closeness is comparable within a mode and query.
  `method` records the ranking algorithm, retrieval modes, models used, AI batch count and `sortBy`.
- Each duplicate group contributes one result. Source filters apply to citation links and field provenance.
  Removed posts and unavailable evidence are excluded.

## HTTP

| Operation | Request | Access and purpose |
| --- | --- | --- |
| `GetAllSources` | `GET /api/sources/available?containerId=<id>` on SCFD | `posts:read`. Returns the filter IDs in `data.sources` and `data.groups`. |
| `GetPostById` | `GET /api/posts/<postId>?containerId=<id>` | `posts:read`. Returns the canonical post and its links. |
| Category search | `GET /api/apartments/search`, `GET /api/houses/search`, and the other routes below | `posts:read`. Starts a listing search or reads a numbered page. |
| `IndexListings` | `POST /api/listings/index?containerId=<id>&limit=32` | Operator. Indexes one batch of 1–64 eligible new or changed listings. |

Each category has its own route under `/api`: `apartments`, `houses`, `rooms`, `townhouses`, `cottages`, `villas`,
`land`, `commercial`, `offices`, `retail`, `warehouses`, `industrial`, `food-service`, `parking`, `basements`, and `bed-spaces`.
The `commercial` route includes commercial and mixed-use listings. A commercial-use apartment also appears under
`apartments`. Filter either route by `transaction` (`sale`, `rent`, `exchange`, or `other`) and `propertyUse`
(`residential`, `commercial`, or `mixed`).

- Native listing facts supply typed property kind and transaction where known. Current validated extraction fills
  missing kinds and transactions and supplies advertised use. A known dwelling or commercial type supplies the
  corresponding use when the ad has no explicit use. An extraction marking an ad invalid excludes it. Listings
  with no evidenced type stay out of category search.

- `containerId` is the UUID of the visible SCFD collection, either the shared pool or a tenant's private collection.
  It scopes all three reads and travels in the query string.
- Source discovery includes eligible registered sources with no posts and only groups represented by those
  sources. Catalog-off, retired and denied sources are omitted. A tenant reading the pool sees shareable
  sources. Each source also reports its availability and model processing setting.
- `includeSourceIds` and `includeSourceGroupIds` intersect when both are supplied. For example,
  include the Afisha group and the Afisha Instagram source to search that channel alone.
  Repeat the query parameter to send more than one ID. `excludeSourceIds` and `excludeSourceGroupIds` remove matching sources.
  An ID in both include and exclude lists for its dimension is a validation error.
- A new search can use `tag` and one `dateFilter`. Send `dateFilter.type`, `dateFilter.start` and `dateFilter.end` in
  the query string. Listing routes accept `postDate` and `collectedDate`. At least one bound is required with the type.
  Date values are inclusive `YYYY-MM-DD` days. An invalid date, repeated scalar field or reversed range returns `400`.
- `postDate` filters on publication days in UTC. `collectedDate` uses first-collected days in UTC. Both sort newest first.
- A date range orders all saved pages in each search mode. Relevance breaks ties within the same date and determines
  the order when the request omits a date range.
- Start a search with `containerId` and optional `searchText` and filters. The request mapper supplies `text` when `mode`
  is omitted. Select `mode=vector` or `mode=ai` explicitly and supply `searchText` for those modes. The response
  reports the effective mode and ranking in `data.method`, including the providers and models used for ranking.
- `pageToken` is an integer page index. Omit it or pass `0` for the first page. Read a saved page on its original
  category route with `containerId`, the returned `searchId` and the desired `pageToken`. Send the saved-search
  fields and an optional `pageSize` for this operation.
  The API rejects a `mode` on a saved-page request. It marks search responses `Cache-Control: no-store`.
- `pageSize` defaults to 5 and accepts 1–500. A saved search uses its initial size by default.
  Supplying a different size recuts its saved ranks into pages of that size.
- The PostgreSQL snapshot expires after one hour and survives host restarts. Each page covers a fixed range of saved
  ranks. It omits changed or unavailable posts, so a page can be short or empty. Use `nextPageToken` while `hasMore`
  is true. Continuing a search reuses its ranking and makes no model calls.
- A new request can reuse a nonempty ranking completed in the last minute. SCFD hashes the normalized search text,
  filter values, container and tenant scope, initial page size and ranking configuration. It returns the existing
  `searchId` and original expiration, and checks current evidence on the first page before reuse.
- `includeAnswer=true` on a new `ai` search adds a model call to generate an answer from up to six first-page hits
  when evidence is available, including when the ranking is reused. AI ranking returns posts by itself.
  Claim citations are 1-based indices into `answer.evidence`. Empty claims indicate insufficient evidence.

```http
GET /api/apartments/search?containerId=<id>&transaction=rent&propertyUse=residential&searchText=balcony
GET /api/apartments/search?containerId=<id>&searchId=<search-id>&pageToken=1
```

## Broker

Register `AddScfdRealEstateClient(…)` with the real-estate host's URL and inject `IRealEstateSearchBroker`.
`SearchListings` takes a typed category and filters. The client uses camelCase model names and repeated source
restrictions. The SDK requires a concrete `PageSize`. Use the previous response's size to keep page boundaries.
`AddScfdClient(…)` continues to register `IScfdReadBroker` for source discovery and post detail on the collector.
The two registrations accept independent URLs and credentials in the same application.

## Local configuration

Start the project from the backend solution with the existing SCFD connection and access settings. For example:

```sh
ASPNETCORE_ENVIRONMENT=Development dotnet run --project service/Scfd.RealEstate.Api --no-launch-profile -- --urls http://127.0.0.1:18453
```

Use `DB_CONNECTION` or `DatabaseSettings:ConnectionString` and the same SCFD tenant keys or Identity grants with
`posts:read`. The database needs the search migrations through `029-search-request-hashes`. The local host applies
pending migrations and a deployed host verifies the migration level on boot.

To enable AI search,
set `Scfd:Processing:Ai:Enabled` and `Scfd:Search:AnswersEnabled` to true. The host seeds the
`harvest-search-rank` and `harvest-search-answer` use cases if missing. `Scfd:Search:AnswerModel` sets their
initial route and defaults to Haiku. The shared AI registry owns the prompts and routes. The inference log
keeps usage and scope with output retention disabled. The existing processing budget applies. The `ai` schema has
one owner, `Scfd.Api`: this host applies and checks the `ai` set as that host's instance (`Migrations:OwnerInstance`,
else `Scfd.Api@{DEPLOY_ENVIRONMENT}`, `@local` when not deployed), so either host may boot first on one database.

Enable embeddings for the container and set `Scfd:Search:EmbeddingModel` to a configured
`<provider>/<model>` under `Ai:Providers`. The source host uses OpenAI-compatible embedding providers.
An in-process host may supply `IPostSearchEmbeddings` directly. Indexing is explicit and keeps only the latest
vector per post in `scfd.post_embeddings`. Searches compare the model identity and the current projection
hash before using a vector. AI search can retrieve its shortlist with keywords alone.

The vector lookup uses exact cosine similarity over the scoped candidates on stock PostgreSQL. Query time
grows with the eligible corpus. Measure it on the intended collection before introducing an approximate index.
An embeddings batch is a separate provider request from the chat inference budget.

Model calls honor the sources' processing modes. An operator can index a container by hand and include
a manual source in a model search by naming it in `includeSourceIds`. Shared pool results for tenants require
shareable citations and provenance.
