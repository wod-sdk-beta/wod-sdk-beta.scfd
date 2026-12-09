# Readers/

Generic readers parse fetched bytes without I/O. Named-source brokers reuse the same web broker with their own reader.

| Implements (Abstractions) | Readers |
|---|---|
| `Readers.ICaptureReader` → `CaptureReadResult` (`Capture`, `DiscoveredUrl`) | JSON-LD `Event`, RSS, Atom, JSON Feed, ICS, sitemap/index, OpenGraph metadata, plain pages with links and media |

- A reader parses a `FetchedDocument`; it fetches nothing.
- `Capture.ContentProjection` excludes metrics, ads, session and CDN tokens, so the content hash moves only on content.
- Generic adapters over these readers implement `Steps.ISourceAdapter` for the `site`, `feed` and `page` read routes, chosen by the source's read method (`Sitemap`, `Feed`, `Page`).

## Composition

`AddScfdReaders()` registers parsers in order: sitemap, feed, ICS, JSON-LD event, plain page. It also registers
`generic-site`, `generic-page` and `generic-feed`, each with `enumerate`,
`detail`, and `check` step brokers. A host separately registers `IPageFetcher`; built-in steps never fetch through an
unpaced `HttpClient`.

- site capture starts at `scope.url`, or `https://{host}/sitemap.xml` (the host of the source URL); other capture starts at `scope.url`, or the host root
- child sitemap entries remain enumeration work; URL-set entries become same-host detail work
- every fetch outcome reaches the engine; only direct 404/410 responses emit strong negative evidence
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
