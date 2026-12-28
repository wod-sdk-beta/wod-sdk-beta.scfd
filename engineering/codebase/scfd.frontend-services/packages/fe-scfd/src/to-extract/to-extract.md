# To extract

Code staged for the shared frontend SDK, `@wod-sdk-beta/fe`, laid out as it lands there. It imports only its own files and
the package's peers, holds no product word and is not exported from the package (`tests/ToExtract.test.ts`).

The staged components and styles are listed in [presentation/presentation.md](presentation/presentation.md).

## foundation

The SDK target is the same folder under `src/`. After the move SCFD imports each name from
`@wod-sdk-beta/fe/foundation/{slice}` and deletes the file here.

| File under `foundation/`                             | Holds                                                              | SCFD uses it in                                   |
| ---------------------------------------------------- | ------------------------------------------------------------------ | ------------------------------------------------- |
| `datetime/TimeUnits.ts`                              | unit constants; the SDK's internal `MsPer*` fold into them         | settings, runs, heatmap, subjects                 |
| `datetime/Weekday.ts`                                | `Weekday` (Sunday 0), `WeekFromMonday`, `isoWeekdayOf`             | `PipelineSchedule`                                |
| `datetime/WallClock.ts`                              | `wallClockIn`, `instantAt` for a time zone given                   | the formatters below                              |
| `datetime/IsoInstant.ts`                             | `instantOf`, `isDayOnly`                                           | `DateWords`                                       |
| `formatters/Age.ts`                                  | `formatAge`, `formatAgo`, `formatShortAge`                         | `DateWords`: `ageOf`, `agoOf`, `shortAgeOf`       |
| `formatters/Span.ts`                                 | `formatSpan`, `formatElapsed`                                      | `DateWords`, `CollectionScheduleWords`            |
| `formatters/Duration.ts`                             | `formatLatency`, `formatMeasuredDuration`, beside `formatDuration` | `ModelAnswerWords`, `PipelineSchedule`            |
| `formatters/Count.ts`                                | `formatShortCount`                                                 | `ModelAnswerWords`                                |
| `formatters/Money.ts`                                | `formatMicroUsd`                                                   | `ModelAnswerWords`                                |
| `formatters/Text.ts`                                 | `codeToWords`, `toSentence`                                        | the run, stop reason, revision and overview words |
| `i18n/DateFormatters.ts`                             | clock, when, date, date and time, calendar day, date range         | `DateWords`                                       |
| `http/HttpStatus.ts`                                 | `HttpStatus` names                                                 | the client, the post, subject and failure views   |
| `primitives/anchoredPositioner/ExtendedPlacement.ts` | the aligned placements `Placement` lacks                           | processed post views                              |

Every formatter takes the words, the locale, the time zone and "now" it needs. SCFD keeps its English words, `en-GB` and
the viewer's zone in `DateWords`.

### Already in the SDK

Present in the pinned 0.0.97 and in the newer source, so nothing here copies them.

| SDK                                                                                                    | SCFD                                                                               |
| ------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------- |
| `createLocaleFormatters`, `monthName`, `weekdayName` (`foundation/i18n`)                               | used for every date, month and weekday name                                        |
| `differenceInMonths`, `differenceInDays`, `isSameDay`, `isSameYear`, `subDays` (`foundation/datetime`) | used                                                                               |
| `capitalize` (`foundation/formatters`)                                                                 | used by `toSentence`                                                               |
| `pluralize` (`foundation/formatters`)                                                                  | could back `plural` (`ContentSourceWords`), which adds the count                   |
| `formatDuration`                                                                                       | other wording: drops zero units and has no decimals                                |
| `RelativeTime`, `formatRelativeTime`, `toRelativeTimeParts`                                            | other wording and thresholds (weeks, `5 minutes`)                                  |
| `parseIsoDate`, `toIsoDateString`                                                                      | `parseIsoDate` is strict and local; `isoDay` (`SubjectWords`) is `toIsoDateString` |
| `TemporalCodecs.isoDuration`, `.clrTimeSpan`                                                           | give `Temporal.Duration`; `minutesOf` and `intervalMinutes` stay in SCFD           |
| `formatMonthYear`                                                                                      | could back `monthHeading` (`SubjectWords`)                                         |
| `Placement` (`TourPopover`), `RecurrenceWeekday`                                                       | four sides only; RRULE tokens, not cron numbers                                    |
