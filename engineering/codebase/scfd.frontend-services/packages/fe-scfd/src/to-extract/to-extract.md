# To extract

Code staged for the shared frontend SDK, `@wod-sdk-beta/fe`, laid out as it lands there. It imports only its own files and
the package's peers -- plus SignalR, which the SDK takes as an optional peer -- holds no product word and is not exported
from the package (`tests/ToExtract.test.ts`).

The staged components and styles are listed in [presentation/presentation.md](presentation/presentation.md).

## foundation

The SDK target is the same folder under `src/`. After the move SCFD imports each name from
`@wod-sdk-beta/fe/foundation/{slice}` and deletes the file here.

| File under `foundation/`                             | Holds                                                                        | SCFD uses it in                                   |
| ---------------------------------------------------- | ---------------------------------------------------------------------------- | ------------------------------------------------- |
| `datetime/TimeUnits.ts`                              | unit constants; the SDK's internal `MsPer*` fold into them                   | settings, runs, heatmap, subjects                 |
| `datetime/Weekday.ts`                                | `Weekday` (Sunday 0), `WeekFromMonday`, `isoWeekdayOf`                       | `PipelineSchedule`                                |
| `datetime/WallClock.ts`                              | `wallClockIn`, `instantAt` for a time zone given                             | the formatters below                              |
| `datetime/IsoInstant.ts`                             | `instantOf`, `isDayOnly`                                                     | `DateWords`                                       |
| `formatters/Age.ts`                                  | `formatAge`, `formatAgo`, `formatShortAge`                                   | `DateWords`: `ageOf`, `agoOf`, `shortAgeOf`       |
| `formatters/Span.ts`                                 | `formatSpan`, `formatElapsed`                                                | `DateWords`, `CollectionScheduleWords`            |
| `formatters/Duration.ts`                             | `formatLatency`, `formatMeasuredDuration`, beside `formatDuration`           | `ModelAnswerWords`, `PipelineSchedule`            |
| `formatters/Count.ts`                                | `formatShortCount`, `countNoun`                                              | `ModelAnswerWords`, the texts                     |
| `formatters/Money.ts`                                | `formatMicroUsd`                                                             | `ModelAnswerWords`                                |
| `formatters/Text.ts`                                 | `codeToWords`, `toSentence`                                                  | `CodeWords`, `RunWords`, state and overview words |
| `formatters/DateFormatters.ts`                       | clock, when, date, date and time, calendar day, date range                   | `DateWords`                                       |
| `formatters/NumberFormatters.ts`                     | `formatNumber`                                                               | the texts, the figures of cards                   |
| `formatters/FormatLocale.ts`                         | `FormatLocale`: the locale numbers, dates and names are written in           | the formatters above, sorted lists                |
| `http/HttpStatus.ts`                                 | `HttpStatus` names                                                           | the client, the post, subject and failure views   |
| `motion/UseMotionLoop.ts`                            | `useMotionLoop`: an endless movement that stops under reduced motion         | the staged flow canvas and orientation gate       |
| `net/signalr/CreateHubClient.ts`                     | `createHubClient`: a SignalR hub that is opened again when it fails or drops | `CreateRunFeedClient`                             |
| `primitives/anchoredPositioner/ExtendedPlacement.ts` | the aligned placements `Placement` lacks                                     | processed post views                              |

Every formatter takes the words, the time zone and "now" it needs, and writes in `FormatLocale`. SCFD keeps its words in
`texts/` and the viewer's zone in `DateWords`.

`createHubClient` needs `@microsoft/signalr` as an optional peer and its own subpath (`foundation/net/signalr`), as
`./router` and `./query` keep theirs. It has the states and the reconnect scheduler of `createSocketClient`, with one
difference: the waits start over only once a connection held for `steadyMs`, not at every open. Still to add on the move:

- a `useHubClient` binding that opens through `onClientReady`, like `useSocket`; the client itself opens at the call.
- `invoke`, once a product that calls its hub takes it (Hijinx, TransportBrain); none of the followers needs it.

Haven's `PipelineHub` and Listing Shelf's `RunsHub` fit as they are: a URL, one handler that decodes, and the state,
whose `open` is the moment to read what was missed. `reconnecting` covers the wait too, which Listing Shelf words as
offline.

### Already in the SDK

Present in the pinned 0.0.97 and in the newer source, so nothing here copies them.

| SDK                                                                                                    | SCFD                                                                               |
| ------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------- |
| `createLocaleFormatters`, `monthName`, `weekdayName` (`foundation/i18n`)                               | used for every date, month and weekday name                                        |
| `differenceInMonths`, `differenceInDays`, `isSameDay`, `isSameYear`, `subDays` (`foundation/datetime`) | used                                                                               |
| `capitalize` (`foundation/formatters`)                                                                 | used by `toSentence`                                                               |
| `pluralize` (`foundation/formatters`)                                                                  | could back `countNoun`, which adds the count                                       |
| `formatDuration`                                                                                       | other wording: drops zero units and has no decimals                                |
| `RelativeTime`, `formatRelativeTime`, `toRelativeTimeParts`                                            | other wording and thresholds (weeks, `5 minutes`)                                  |
| `parseIsoDate`, `toIsoDateString`                                                                      | `parseIsoDate` is strict and local; `isoDay` (`SubjectWords`) is `toIsoDateString` |
| `TemporalCodecs.isoDuration`, `.clrTimeSpan`                                                           | give `Temporal.Duration`; `minutesOf` and `intervalMinutes` stay in SCFD           |
| `formatMonthYear`                                                                                      | could back `monthHeading` (`SubjectWords`)                                         |
| `createPoller` (`foundation/net`)                                                                      | used by `ConsolePool`                                                              |
| `useAbortableResource` (`foundation/async`)                                                            | does not cover `createLatestRead` (§ Looked at and left in SCFD)                   |
| `Placement` (`TourPopover`), `RecurrenceWeekday`                                                       | four sides only; RRULE tokens, not cron numbers                                    |

## router

| File under `router/`        | Holds                                                                                                | SCFD uses it in                                    |
| --------------------------- | ---------------------------------------------------------------------------------------------------- | -------------------------------------------------- |
| `hooks/UseFilterAddress.ts` | `useFilterAddress` and, for filters of one text each, `useTextFilterAddress`: filters in the address | the filter bar, Runs, Pipelines, Logs, Discoveries |

- It takes the app's router as an option and falls back to the window's address, so it needs no vue-router. A binding in
  `router/adapters/vueRouter/hooks` can pass `useRouter()`.
- It serves Ocharo Events' `bindAddressFilters` with `router: useRouter()` alone: a copy of that app passes its own tests
  on this file. `active` and `followed` are Ocharo's, `isClearedOnLeave` is SCFD's.
- `useTypedSearchParams` holds one text per key and follows no outside state, so it does not replace it.

## Looked at and left in SCFD

- `createLatestRead` (`ConsoleRead`): `useAbortableResource` holds the one value of one read, loads at creation, clears
  the failure on each reload, so a stale notice would blink, and answers a superseded caller before the newer read
  lands.
- `ConsoleRead` (`createReadSlot`, the write deadline) and `ReadState`: no second product keeps a last good value beside
  a failed refresh. Those seen hold a value, a failure and a pending flag, which is `useAbortableResource`, or four
  states with nothing stale (TNIS `LoadState`).
- `BundledRead`: Listing Shelf's burst of finished runs is a plain trailing debounce, which `debounceAsync` covers; no
  other product needs a least gap between reads.
- `ReadFailure`: it words a state, while the notices of Events and Identity word a failure. `DataRegion` has the failed
  first load with **Retry**, and says nothing of a failed refresh.
- Ocharo's `useFocusRefetch` reads again when the tab returns, at most once a minute; the pool has no such least time.
