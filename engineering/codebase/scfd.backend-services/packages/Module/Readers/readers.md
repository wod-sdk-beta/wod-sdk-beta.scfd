# Readers/

Generic readers parse fetched bytes without I/O. Named-source brokers reuse the same web broker with their own reader.

| Implements (Abstractions) | Readers |
|---|---|
| `Readers.ICaptureReader` → `CaptureReadResult` (`Capture`, `DiscoveredUrl`) | JSON-LD `Event`, RSS, Atom, JSON Feed, ICS, sitemap/index, OpenGraph metadata, plain pages with links and media |

- A reader parses a `FetchedDocument`; it fetches nothing.
- `Capture.ContentProjection` excludes metrics, ads, session and CDN tokens, so the content hash moves only on content.
- Generic adapters over these readers implement `Steps.ISourceAdapter` for the `site`, `feed` and `page` read routes, one per read method (`Sitemap`, `Feed`, `Page`).

## Composition

`AddScfdReaders()` registers parsers in order: sitemap, feed, ICS, JSON-LD event, plain page. It also registers
`generic-site`, `generic-page` and `generic-feed`, each with `enumerate`,
`detail`, and `check` step brokers. They serve no source until the host says which read methods it leaves to them:
`BindGenericReaders(ContentSourceReadMethod.Feed)` ([reader binding](../Engine/engine.md#reader-binding)). A source another reader is
bound to stays with that reader. A host separately registers `IPageFetcher`; built-in steps never fetch through an
unpaced `HttpClient`.

- site capture starts at `scope.url`, or `https://{host}/sitemap.xml` (the host of the source URL); other capture starts
  at `scope.url`, or the source URL
- child sitemap entries remain enumeration work; URL-set entries become same-host detail work
- every fetch outcome reaches the engine; strong negative evidence comes only from a direct 404/410, or from a named
  reader that reads the page as removed
- `cf-mitigated: challenge` reports a challenge to the engine and triggers the existing host pause
- cached 304 bodies are reparsed, so a crash after the HTTP validator was saved cannot lose a capture
- an empty JavaScript shell returns `renderRequired`; rendering remains an optional, unbound capability
- a named reader composes through the same web broker alone, never ahead of these generic ones: a page it cannot read is
  unrecognized, not a generic post. `telegram-preview` (`sources/Telegram/telegram.md`) reads a channel's
  `t.me/s/{username}` preview, one capture per message
- a named reader that also implements `IChallengeDetector` joins the fetch's challenge chain behind the generic detector:
  OLX and Domtut flag their own challenge pages, a 200 included, so the host backs off instead of the page failing to parse

## Format boundaries

- XML disables external entities and DTDs and bounds the parsed document size
- RSS, Atom and JSON Feed are moving windows. Missing items supply no deletion evidence
- to poll a site-approved JSON Feed 1 or 1.1 endpoint, register a `Feed` source and set the pipeline's `scope.url` to
  the feed URL. The reader accepts `application/feed+json` and versioned feeds served as `application/json`
- ICS captures each master or explicitly supplied recurrence instance; recurrence rules remain data with a warning,
  rather than synthesized occurrences. Floating times retain `TZID`; all-day `DTEND` keeps its exclusive calendar boundary
- sitemap `lastmod` is retained as source evidence and never used here to skip a fetch
- OpenGraph metadata is read from the supplied page; oEmbed fetching is not implemented
- feed-local IDs remain source-local, so a short GUID cannot merge unrelated feeds
- a response decodes by the charset its header names; the readers register the runtime's code-page provider once, so a
  legacy charset such as `windows-1251` reads, and an unknown one falls back to UTF-8

## Step broker

- a check proves only the page it asked for: the landing compares path and query after normalization, ignoring tracking
  parameters, the fragment and a trailing slash, never scheme and host (redirects stay on the host); a redirect to a listing or
  the home page proves nothing about the link
- a detail page the source marks removed answers 200 with a page its reader refuses, and that retires the link
- a parse failure carries the reader's own reason on one line within `ReasonLimit` (300) characters
- a 304 replays the stored body of the last 200 from the address: readers judge it as that 200, so a reader that accepts only
  200 still reads an unchanged page; the fetch trace and the signal keep the 304
- an ICS `UID` is the origin key only when globally unique (an http, https or urn URI, a GUID, or `local@domain` with a dotted
  domain); a short id such as `1` stays local to its calendar, as feed-local IDs do
- a named reader registered by `AddScfdWebBroker` reads alone: a page it cannot read is unrecognized, never handed to the generic readers
