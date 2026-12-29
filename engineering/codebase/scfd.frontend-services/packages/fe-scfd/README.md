# @wod-sdk-beta/fe-scfd

The SCFD domain's UI: the contract's TypeScript mirror, a client for the service's registry, and the management
screens a console composes.

- **Kit** — `createRegistryClient` reads sources and pipelines from the consumer's own backend (Form 1, the
  default same-origin client) or the running SCFD service (Forms 2 and 3, `createRegistryClient({ baseUrl, apiKey })`).
  `createSubjectsClient` reads the subjects posts are about over `api/subjects`: search, a subject's years, its posts,
  the calendar and the change feed.
- **Admin** — the console's page panels; the service's own console composes them, and a central console or a
  product's admin page imports the same export.
- **Console** — `ScfdConsoleProvider` opens one console session (the connection, the open workspace and its data) and
  shares it with page panels in the operator's words — source, publisher, section, collection, subscriber: `HomePanel`;
  `ContentSourcesGallery` (publishers as tiles, then each publisher's sources as cards or rows, with search and state
  filters, `ContentPublishersDialog` behind its Publishers button); `ContentSourcePanel` (a source's header card over
  its Overview, Posts, Processed, Pipelines, Runs and, for operators, Settings tabs; Posts shows what the source gave,
  Processed what the AI made of it; a post opens on its own page, `PostPanel`, with its images, facts and revisions);
  `SubjectsPanel` and `SubjectPanel` (the subjects posts are about, each with its years, runs and posts);
  `SubscribersPanel`; `AccessPanel`. A section is turned on from the adapter's own section list, never a typed URL.
  `ScfdConnectPanel` fills the host's frame and signed-out screen. Pass the same `feedback` bus to the provider and the
  host's `FeedbackToastHost` to show command and refresh notices. The `ConsoleNotices` panel serves hosts that use
  inline feedback. The provider's optional `ScfdClient` works in every form. Without a client it offers an API-key
  connection held only in memory, and makes no authenticated requests until the user connects. The host app owns routes
  and the frame; its `navigation` option resolves each `ConsolePlace` a panel links to, and that option's `router` (a Vue
  Router) keeps the page filters in the address; without it they are written to the window's address. `go` may be asked
  with `isReplacing` to open a place in the open one's step of the history.
- **Identity** — a host can supply a managed cookie client, sign-in path, granted permissions and account slot.
  `RegistryClientOptions` forwards the frontend SDK's `scope`, `onUnauthorized` and `antiforgery` options to all
  three SCFD clients. The app composes the shared BFF strategy; the panels hold no client secret or OIDC token.
  The panels offer run, stop, pause and pipeline edits only to an operator: pass `isOperator: true` for one, whatever
  scopes the session holds. Without the option only a key the console connected itself can be one, when the server
  answers it the operator's catalog, or a 500 past its access check; a catalog read that fails for another reason than
  access fails the connect. Pass `permissions` as well: without them the server decides, so the Access page lists
  nothing the session can do and Subscribers offers no Register form. An operator's own key holds every permission.

- **Language** — the console speaks English, Russian and Uzbek. Pass `language` to `ScfdConsoleProvider` (`en` by default)
  and it follows the prop, one language per page; Russian and Uzbek load when chosen. `loadConsoleLanguage` loads one
  ahead. A host with its own texts in the same languages uses `createHostLanguage`: it keeps the reader's choice, loads
  both sets together and gives `ConsoleLocales` to the SDK's account menu. A client made with `language: consoleLanguage`
  sends it as `Accept-Language`.

```bash
pnpm add @wod-sdk-beta/fe-scfd @wod-sdk-beta/fe vue
```

```ts
import { createRegistryClient, createScfdClient } from '@wod-sdk-beta/fe-scfd/kit';
import { RegistrationRouteConstants, type ContentSourceOverviewModel } from '@wod-sdk-beta/fe-scfd/contracts';
import { ScfdConsoleProvider, ContentSourcePanel, ContentSourcesGallery } from '@wod-sdk-beta/fe-scfd/admin';
```

The panels are styled with Tailwind utilities on the fe sdk theme; add the package to the consumer's Tailwind sources:

```css
@source '../../node_modules/@wod-sdk-beta/fe-scfd/dist';
```

| Export        | Holds                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      |
| ------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `./contracts` | `TenantModel`, `ContentSourceModel`, `PipelineModel`, `ScheduleModel`, the Sources area's `ContentSourceOverviewModel`, `ContentPublisherDto`, `ContentSourcePostModel`, `ContentSourceProcessedPostModel`, `ContentSourceProcessedPostDetailsModel` and `PostRevisionModel`, the subject reads' `SubjectSummaryModel`, `SubjectTimelineModel`, `SubjectPostModel`, `SubjectCalendarEntryModel` and `SubjectEvent`, the enum labels, `RegistrationRouteConstants`, `ScfdScopeConstants`, `ApiKeyConstants` |
| `./kit`       | `createRegistryClient`, `createScfdClient`, `createSubjectsClient`                                                                                                                                                                                                                                                                                                                                                                                                                                         |
| `./admin`     | `ScfdConsoleProvider`, `useScfdConsole` and the page panels it serves                                                                                                                                                                                                                                                                                                                                                                                                                                      |

The contracts export run, host-health, post/link, subscription, delivery-event and cursor-page models too.
The console session cancels stale reads on workspace changes and disconnect, reads again when the hub tells of a run's
change, and polls every five seconds while visible when it has no hub. The panels use the shared fe SDK controls and
theme. The service applies the `platform` chalk/forest ambient-glass theme.

## Wire reads

- Post sorts are each newest first: `posted` is the publisher's date, falling back to first collected; `collected` is first collected; `deleted` is the time a post went gone, live posts after the gone ones.
- A posts query ORs the values of one filter key and ANDs the keys; an empty list or a missing key filters nothing; a key the server does not know is ignored and echoed back in the page's `ignored`.
- A facet counts the search and every selection except its own; zero-count options stay, in a fixed order, and a selected option is always present.
- `listRuns(pipelineIds)` reads the newest 50 runs of each named pipeline, or of every pipeline for an empty list, newest queued first; one unknown id fails the read with 404, and the server takes at most 100.
- `ContentSourceRunQuery` reads one keyset page of the runs of every pipeline of a source, newest queued first; wire names follow the be SDK's token paging (`pageToken`, `pageSize`); every field is optional.
- Run time bounds are ISO 8601 instants and either bound limits the results to finished runs; `to` must be after `from`; the server clamps the page size to 1 through `ContentSourceRunLimits.max` and uses its default when omitted.
- `ContentSourceRunPage` carries the matching `totalCount` and the source's whole-history `counts`; an absent `nextPageToken` ends the collection.
- `ContentSourceRunCounts` counts a source's runs over its whole history, whatever the page's filters; a client that learns of one run's change patches that pipeline's entry and sums again, without a recount.
- `RunModel.isAttentionNeeded` mirrors `RunAttention.IsMatch`: failed, interrupted, or partial for a reason other than `pageLimit` / `itemLimit`.
- `getContentSourceSummary` reads each section's stages now and next, what needs the operator and its days of activity.
- The overview's processed count is the posts that carry a completed tags answer, the total of the unfiltered processed list.
- An overview row's `isAvailable` is required: false means this host has not loaded the source's package, so nothing of it runs or is due, while its stored switches, posts and run history still read; running it answers 409, or 403 when it is also not `active` (such as retired), turned off or an import source.
- `GET api/content-sources/{id}/processed/{postId}` opens one processed post in full; `POST api/content-sources/{id}/processed/query` takes the posts query's shape without its one-post narrowing.
- An evidence key is the field's JSON path as the flags name it: `occurrences[0]`, `prices[1]`, `registration.opens`, `registration.deadline`, `price` or `rentalTerms.deposit`.
- A pass's attempts are every call the inference log holds for it over the revision its answer is about, oldest first: failed calls and earlier re-runs beside the one whose id is `inferenceId`; empty for a rule's answer or without an inference log.
- `CatalogContentSourceModel` is one source the image registers, a publisher or a site, keyed like `ocharo.afisha`, with whether this instance turned it on; operators read the whole catalog.
- `createSubjectsClient` implements `ISubjectsBroker` over `api/subjects`, over the pool: the subjects page by page or the best matches of a name, a subject with its occurrences by year, its posts page by page, the calendar of occurrences and the change feed; every read needs `posts:read`.

## Package build

- `vite.config.ts` emits one entry per public export, declarations from vue-tsc (`tsconfig.build.json`), and every source module as its own file under its `src/` path, so a consumer's bundler places each panel in its route's chunk instead of loading the whole admin export up front.
- `node scripts/check-package.mjs [--output <path.tgz>]` packs the package as npm would publish it, installs the archive into a throwaway consumer beside its peers, imports the runtime-safe entries and type-checks every export through the manifest only; it fails when `./contracts`, `./kit` or `./admin` is missing; `--output` keeps the checked archive for the publish.
