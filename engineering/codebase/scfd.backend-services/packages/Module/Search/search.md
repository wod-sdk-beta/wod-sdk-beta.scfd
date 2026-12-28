# Real-estate listing search

`Scfd.RealEstate.Api` serves listing search as a separate process over the SCFD database. Each route fixes the
property category. The host shares SCFD's caller scope, ranked reads and saved pages. Each hit has an original
URL and listing facts from the native projection and current validated extraction. The collector exposes
source discovery and full post reads.

## Ranking

- The weighted PostgreSQL full-text index uses titles, English titles when present, places, type, domain,
  topics and a bounded excerpt from the source caption or body. The `simple` dictionary keeps the source language.
- Fields such as IDs, counters, media and contact records stay outside the projection. The existing phone scrub
  applies before a provider call.
- `text` is the default. With no `searchText`, it browses matching listings by newest publication first unless a
  date filter sets the sort. Full-text search retrieves word matches. An exact title scores 1. Other results combine
  the share of query terms matched, a phrase boost and weighted proximity. Text search makes no provider calls.
- A search ranks up to 10,000 matches exactly. Of more, it ranks the 10,000 that come first by the exact title, the share of
  terms, the phrase and how much weight the places of a word carry, which is the same order unless a post repeats a word.
  Where filters leave fewer than a search saves, it takes more, down to the last match. A search by the day of an event ranks
  every match, since that day is known only once a post is read.
- `ai` reranks a shortlist of up to twice the initial page size, with a minimum shortlist capacity of 64.
  The shortlist is the head of the keyword ranking. The response indicates when ranking was limited to a
  shortlist. Haiku scores every candidate against a fixed relevance rubric in batches
  of 32. Batches share the first successful model and prompt version and run up to four at once after the first.
  Zero-score candidates are dropped, and ties preserve the retrieval order.
- Each hit carries its rank and closeness on a 0–1 scale. Closeness is comparable within a mode and query.
  `method` records the ranking algorithm, retrieval modes, models used, AI batch count and `sortType`.
- Each duplicate group contributes one result: a browse keeps whichever duplicate it matches, the newer one when both
  match. Source filters apply to citation links and field provenance.
  Removed posts and unavailable evidence are excluded.

## Query shape

- A match is found and ordered by its row in `scfd.post_search_terms` (migration `109`): the text vector, the title and the
  listing facts the post states, built once per write, never per search. A trigger on `scfd.posts` keeps the row for every
  writer, and only for a live, unmerged and unpurged post, so a post without a row is one no search returns.
- `PoolSql` takes the first matches from those rows with a cheap order (`ts_rank`), and `MatchSql` opens the posts of that pool
  alone: links, provenance, tags, duplicates and the exact closeness (`ts_rank_cd`, too slow to run for every match of a common
  word). `SearchKeywordsAsync` asks for a larger pool while the filters `PoolSql` leaves out keep too few.
- The words reach the statement as values the planner sees, so it knows a common word from a rare one; `TermsSql` splits the text
  in a call of its own.
- `PostgresPostSearchRepository` reads the stored `p.base` once per row: every expression over it would fetch and decompress
  the JSON again, so `PostContent` takes `#> '{}'`, the whole base detoasted, and the content hash and the tag filter come from
  that copy. Each `OFFSET 0` keeps the planner from inlining a value back into every reader; the field is declared before the
  fields built from it, because static fields initialize in textual order.
- A saved page always reads the tag row `t`, so it always needs the content hash. A real-estate match reads the content hash
  once in `PostContent`; any other match skips it, so `t`, often unused there, drops out of the plan and the base read with it.
- The listing facts a post states itself (`scfd.stated_listing`) are the native projection's kind and offered transactions,
  else a BirBir apartment rental's (the source-fields schema of a BirBir ad marks it); null where the post states none, and
  the current extraction answer fills them in `RealEstateJoin`. `StatedListingAllowed` keeps a post that states another
  category or transaction out of the pool. The answer joins on the hash `PostContent` computed; the facts the post states
  outrank it, and the rest come from one detoasted copy of the answer, each computed once per row behind its `OFFSET 0`.
- The base may combine links: every recorded contributor to a returned field, one other than the requested source included,
  passes the same visibility and processing rules as the citation.
- A post of another kind matches only through a done tag of the requested kind: the `EXISTS` drops a post with none before
  its content is read and hashed, and `t` then requires that tag to describe the current content.

## HTTP

| Operation | Request | Access and purpose |
| --- | --- | --- |
| `ListAvailableContentSourcesAsync` | `GET /api/content-sources/available` on SCFD | `posts:read`. Returns the filter IDs in `data.contentSources` and `data.contentPublishers`. |
| `GetPostAsync` | `GET /api/posts/<postId>` | `posts:read`. Returns the canonical post and its links. |
| Category search | `GET /api/apartments/search`, `GET /api/houses/search`, and the other routes below | `posts:read`. Starts a listing search or reads a numbered page. |

Each category has its own route under `/api`: `apartments`, `houses`, `rooms`, `townhouses`, `cottages`, `villas`,
`land`, `commercial`, `offices`, `retail`, `warehouses`, `industrial`, `food-service`, `parking`, `basements`, and `bed-spaces`.
The `commercial` route includes commercial and mixed-use listings. A commercial-use apartment also appears under
`apartments`. Filter either route by `transactionType` (`sale`, `rent`, `exchange`, or `other`) and `propertyUseType`
(`residential`, `commercial`, or `mixed`).

- Native listing facts supply typed property kind and transaction where known. Current validated extraction fills
  missing kinds and transactions and supplies advertised use. A known dwelling or commercial type supplies the
  corresponding use when the ad has no explicit use. An extraction marking an ad invalid excludes it. Listings
  with no evidenced type stay out of category search.

- Source discovery includes eligible registered sources with no posts and only publishers represented by those
  sources. Catalog-off and retired sources are omitted. Each source also reports its availability and model processing setting.
- `includeContentSourceIds` and `includeContentPublisherIds` intersect when both are supplied. For example,
  include the Afisha publisher and the Afisha Instagram source to search that channel alone.
  Repeat the query parameter to send more than one ID. `excludeContentSourceIds` and `excludeContentPublisherIds` remove matching sources.
  An ID in both include and exclude lists for its dimension is a validation error.
- A new search can use `tag` and one `dateFilter`. Send `dateFilter.type`, `dateFilter.start` and `dateFilter.end` in
  the query string. Listing routes accept `postDate` and `collectedDate`. At least one bound is required with the type.
  Date values are inclusive `YYYY-MM-DD` days. An invalid date, repeated scalar field or reversed range returns `400`.
- `postDate` filters on publication days in UTC. `collectedDate` uses first-collected days in UTC. Both sort newest first.
- A date range orders all saved pages in each search mode. Relevance breaks ties within the same date and determines
  the order when the request omits a date range.
- Start a search with optional `searchText` and filters. The request mapper supplies `text` when `modeType`
  is omitted. Select `modeType=ai` explicitly and supply `searchText` for it. The response
  reports the effective mode and ranking in `data.method`, including the providers and models used for ranking.
- `pageToken` is an integer page index. Omit it or pass `0` for the first page. Read a saved page on its original
  category route with the returned `searchId` and the desired `pageToken`. Send the saved-search
  fields and an optional `pageSize` for this operation.
  The API rejects a `modeType` on a saved-page request. It marks search responses `Cache-Control: no-store`.
- `pageSize` defaults to 5 and accepts 1–500. A saved search uses its initial size by default.
  Supplying a different size recuts its saved ranks into pages of that size.
- The PostgreSQL snapshot expires after one hour and survives host restarts. Each page covers a fixed range of saved
  ranks. It omits changed or unavailable posts, so a page can be short or empty. Use `nextPageToken` while `hasMore`
  is true. Continuing a search reuses its ranking and makes no model calls.
- A `text` search saves at most 5,000 ranks, ten pages of the largest size. When more posts matched, every page
  reports `isCandidateLimitReached`, and the last saved page reports `hasMore` false.
- A new request can reuse a nonempty ranking completed in the last minute. SCFD hashes the normalized search text,
  filter values, tenant scope, initial page size and ranking configuration. It returns the existing
  `searchId` and original expiration, and checks current evidence on the first page before reuse.
- `includeAnswer=true` on a new `ai` search adds a model call to generate an answer from up to six first-page hits
  when evidence is available, including when the ranking is reused. AI ranking returns posts by itself.
  Claim citations are 1-based indices into `answer.evidence`. Empty claims indicate insufficient evidence.

```http
GET /api/apartments/search?transactionType=rent&propertyUseType=residential&searchText=balcony
GET /api/apartments/search?searchId=<search-id>&pageToken=1
```

## Broker

Register `AddScfdRealEstateClient(…)` with the real-estate host's URL and inject `IRealEstateSearchBroker`.
`SearchListingsAsync` takes a typed category and filters. The client uses camelCase model names and repeated source
restrictions. The SDK requires a concrete `PageSize`. Use the previous response's size to keep page boundaries.
`AddScfdClient(…)` continues to register `IContentSourceDirectoryBroker` for source discovery on the collector;
`IPostBroker` (`AddScfdDataClient`) reads a post.
The two registrations accept independent URLs and credentials in the same application.

## Local configuration

Start the project from the backend solution with the existing SCFD connection, access and Files (`Scfd:Assets:Files`)
settings. For example:

```sh
ASPNETCORE_ENVIRONMENT=Development dotnet run --project service/Scfd.RealEstate.Api --no-launch-profile -- --urls http://127.0.0.1:18453
```

Use `DB_CONNECTION` or `DatabaseSettings:ConnectionString` and the same SCFD tenant keys or Identity grants with
`posts:read`. The database needs the search migrations through `109-post-search-terms`. The local host applies
pending migrations and a deployed host verifies the migration level on boot.

To enable AI search,
set `Scfd:Processing:Ai:Enabled` and `Scfd:Search:AnswersEnabled` to true. The host seeds the
`harvest-search-rank` and `harvest-search-answer` use cases if missing. `Scfd:Search:AnswerModel` sets their
initial route and defaults to Haiku. The shared AI registry owns the prompts and routes. The inference log
keeps usage and scope with output retention disabled. The existing processing budget applies. The `ai` schema has
one owner, `Scfd.Api`: this host applies and checks the `ai` set as that host's instance (`Migrations:OwnerInstance`,
else `Scfd.Api@{DEPLOY_ENVIRONMENT}`, `@local` when not deployed), so either host may boot first on one database.

Embeddings are off until search and RAG are designed: `061-drop-post-embeddings` dropped `scfd.post_embeddings`, and
`ai` search takes its shortlist from keywords alone.

Model calls honor the sources' processing modes. A search includes a manual source in a model call by naming it in
`includeContentSourceIds`.
