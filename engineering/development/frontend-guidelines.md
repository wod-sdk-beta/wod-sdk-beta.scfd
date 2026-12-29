# wod-sdk-beta.scfd — Frontend Development Guidelines

Defer to `wod-ws/conventions/development/frontend/`.

## Workspace

- Frontend root: `engineering/codebase/scfd.frontend-services/`; Node `24.11.0` from `.nvmrc`, `pnpm@10.33.2`.
- `packages/fe-scfd` is `@wod-sdk-beta/fe-scfd`, published to npm: `./contracts` (the TypeScript mirror of the
  registry contract), `./kit` (`createRegistryClient`, `createScfdClient`, `createSubjectsClient`) and `./admin` (the
  console's provider and page panels). It peers `@wod-sdk-beta/fe` at `>=0.0.n <0.1.0`, `n` the pinned
  version; `check:package` enforces it and fails when one of the three exports is missing.
- `apps/web` is `@scfd/web`, private: the console, one route per page (Home; Sources and a source with its Overview,
  Posts, Processed, Pipelines, Runs and Settings tabs; Available sources; Pipelines, one pipeline and its stages;
  Subjects and one subject; Subscribers; Access; Media) inside the fe sdk `AppFrame`. Posts shows the original post. The
  post page (`/sources/{id}/posts/{postId}`) sets the photos and a listing's fact panels (property, building and finish,
  one per feature group) in a main column beside a 22rem side column (offer, place, capture, revisions); its header
  links the processed post when one exists, and processing answers live only there. Processed uses the same media
  proportions and shows the model's fields and AI brand mark. Event dates and stated event languages sit in the
  extraction summary. The AI brand mark (`@wod-sdk-beta/fe/domain/aiBrands`) has a tooltip with the model, cost,
  latency, tokens and prompt version. The processed post page (`/sources/{id}/processed/{postId}`) puts the original
  title and the post's dates above the page, as the post page does, then centers the full photo and shows tags,
  extraction evidence and AI passes; the tags and links sit in a side column. The tab labels carry no count
  (`ContentSourcePanel`) and a pill first in the filter row reads the match count (`12 of 88`) only while a search or
  filter narrows; hosted pages join as consumers forward to them. On screen it says source, publisher, section,
  collection and subscriber, never host lane, tenant or scope names; a stage's pipeline goes by its initials (`PPC`,
  `PFC`, `PCP`) in compact places and by its full name in headings and sentences (`product/glossary.md` § Stages). It
  takes `fe-scfd` by `workspace:*`, through its `exports` only — the way a product would; the package never imports
  `apps/`.
- The console counts a run as needing attention -- Home's failed count, Runs' "Needs attention" chip -- when it
  failed, was interrupted, or ended `partial` for a reason other than `pageLimit` or `itemLimit`; a run that stops
  at its own limit is a normal stop (`ConsoleFormat.isFailedRun`).
- The Overview's activity grid (`ContentSourceActivityCells`) draws UTC days from the source's first run, failure or new
  post to today, at least ten week columns, all 371 days of the summary while none: danger with a cross on a failed run,
  else success; fill 0 empty, 1 runs without new posts, 2-4 by new-post terciles; new posts but no run is success 1 (a
  toneless day draws empty). A day opens Runs at `?day=YYYY-MM-DD`, its UTC `[from, to)` alongside the chips.
- App source uses `bootstrap`, `presentation`, `application`, `domain`, and `integration` layers.
- Routes live in `src/bootstrap/router/Routes.ts` on the fe sdk router (`createAppRouter`, `lazyPage`); a new hosted
  page is one route there, its path written in that file, its props decoded from the route.
- The kit is form-agnostic: it calls the consumer's origin (Form 1) or the service's (`baseUrl`), never both, with the
  SCFD API key in `X-Api-Key` when one is given.
- Management screens live in `fe-scfd/src/admin/`, exported as `./admin`, each taking an optional client; the console page composes them, and a central console or a product's admin page imports the same export.
  The console never builds a management screen of its own.

## Screens

- The console serves three classes: phone, tablet and desktop. Desktop is primary; phone and tablet adapt it.
- `AppRoot` declares them once with `provideDeviceTargets([Phone, Tablet, Desktop], TailwindBreakpoints)` from
  `@wod-sdk-beta/fe/foundation/device`; the console keeps Tailwind's default breakpoints. `AppFrame` follows the
  provided class by itself, so a landscape phone (844 × 390, finger) gets the phone layout with its bottom bar.
- A script reads the class only through `useDeviceClass()`; never `window.innerWidth` or an ad hoc media query.
- CSS follows the class through the SDK variants `phone:`, `tablet:`, `desktop:` and their `not-*` wherever the
  decision is which layout the shell serves: the trail's breadcrumb against the phone title, the bar's controls
  against the same controls above the page, the publisher pill the phone has in place of the breadcrumb. They are written as
  overrides of an unattributed base, for the class is set after mount. `sm:`..`2xl:` and container queries stay for
  width-only decisions: column counts, truncation, spacing, a column dropped for room. A test that needs the class
  mounts under the console root (`apps/web/tests/DeviceClass.test.ts`).
- Verify the three classes at the sets in `wod-ws/conventions/development/frontend/shapes/app/responsive/widths-manual.md`
  (by hand) and `.../widths-automated.md` (by tests), phone and tablet in both orientations. Wiring:
  `.../responsive/device-class.md`.

## Post card galleries

- Every post card gallery (Posts, Processed) fills auto columns at `postGalleryMinColumnWidth` from
  `PostGalleryStyles.ts`, so the sidebar open or collapsed to its rail changes the count (four to five at 1440).
  Review tablet and phone column counts separately.
- Over cover images, use the Ocharo Events glass badge treatment. `InertPill` with `InertPillVariant.Tint`
  uses the SDK tint surface, a dark translucent wash, and white icon and text; `Frost` sits on an already blurred panel. Keep labels short and provide a meaningful
  accessible name for each icon-only pill.
- A post card's pills keep the darker shade of a card without a photo until the photo it shows has loaded, and for good
  when it fails, so white text reads on the pale tile and nothing changes on a failure (`data-pictured`,
  `imagelessCardPillClass`). Its fade is stronger for as long (`UnpicturedCardFade`), so the title keeps 4.5:1 there.
- What lies over a photo takes `OverMediaStyle`, and what a card shows only on hover or focus takes `MediaCardReveal`
  (`src/to-extract/presentation/display/overMedia`); `MediaCardCarouselControls` draws a card's arrows.
- Listing cards lead with an offer pill and share one layout for price, rooms, area, floor and location. Keep
  the original title available as the card link's accessible name and on the detail page. Flag conflicting
  floor values for review and keep the captured values in the detailed record.
- Use distinct icon and time pills for the external publication and first collection, and keep the two dates
  independent. No server response carries a move-in day, so no card shows one.
  The megaphone is what the platform did: `Megaphone` posted, `MegaphoneOff` removed. The magnifier is what SCFD did:
  `ZoomIn` collected (first found), `SearchCheck` last checked (a source's last collection). `Eye` never marks a time.
- The columns follow the content width: 1 on phones, 2 on tablets, 2-3 at 1024, 3-4 at 1280, 4-5 at 1440, 5 at 1920.

## Trail and publisher names

- The console trail on a tablet or desktop reads `Sources › [publisher glyph] publisher › [type glyph] source`. The source
  crumb always carries a title, never its glyph alone and never the host name. It is the type glyph and the type label
  (`platformInstanceTypeLabel`: "Website", "Instagram", ...) when the source is the only one of its read method under its publisher,
  and the glyph and the source's name when the publisher holds two or more of that type, so they can be told apart. A source
  whose publisher the list does not return keeps the glyph and its name. The crumb's hover `title` is always the
  source's name. The phone bar's one title stays the source's name, never the type label.
- A publisher goes by its `name` everywhere: the trail's publisher crumb, the sidebar tree, the publisher tile and
  section heading on Sources, search, the Publishers dialog and the Settings publisher line.
- Every source has a publisher, a lone source included. The console's `Other` bucket and the trail's unknown-publisher
  case are only a safety net for a publisher the list does not return.

## Shell

- `ConsoleTrail` keeps the breadcrumb and the phone trail in the DOM; the `phone:` / `not-phone:` variants switch them,
  and before the class is set the breadcrumb shows. A plain left click on a same-origin trail link goes through the
  router, as the frame's own trail does.
- A crumb (`TrailItem`) may lead with a glyph, drawn through the breadcrumb's `label` slot; its `title` is the hover text
  naming what the label shortens -- the source's name for a type label, the stage's full name for its initials.
- `TrailLabel` shortens a long label with an ellipsis on one line, so the trail never overflows a 320px bar; the hover
  text keeps the full words -- a glyph crumb's `title`, else the label. A plain crumb whose `title` differs from its
  label (a stage's pipeline by its initials) shows the title in a tooltip and hands it to screen readers in place of the
  short label.
- `showsNameBesideGlyph` (`ConsoleCrumbs`) picks the source's name over its type label for a source filed under no
  publisher, or whose publisher holds another source read the same way (two Instagram accounts); a lone source of its
  type is labelled by the type.
- `AppLayout` trail: `Page › publisher › source › tab › post`, the last the current page. The page is the first crumb on
  every page, never its sidebar section. The publisher leads with its glyph and is left out for a source with no
  publisher or an unknown one; the source leads with its type glyph and carries the type's label, or its name where
  `contentSourceCrumbOf` says so. A post and a subject are named by the title their page sets (`pageTitle`), `Post` or
  `Subject` until it is read. The phone's short trail reuses these crumbs.
- `phoneTrailOf` draws glyph crumbs on one line when any item has a glyph, an earlier one keeping its words up to half
  the bar and the current page taking the rest and trimming; otherwise the page's one plain title. A source's page or
  tab shows its publisher (when it has one) and the source, each with its glyph, never the page root or a tab; a post
  shows the source, linked, then the post's title; any other page its own name, plain; no trail is empty. A plain crumb
  named by its initials hands over its full words as the plain title.
- `AppLayout` sits on the fe sdk `AppFrame`: the logo and version above the sidebar, the sidebar toggle, the trail, the
  Cards | Rows switch on the galleries (Sources, Available, a source's Posts), the workspace switch and the account
  menu. The sidebar collapses to an icon rail, remembered under `scfd.sidebar-collapsed`. On a phone the frame hides the
  top bar while the reader scrolls down and brings it back on the way up.
- A source's page locks its head (`LockedHeadLayout`, `data-page-locked`): from tablets up the page column hands it
  main's height, its tab scrolls on its own and the page keeps the 40px end inside its own scroll region.
- The frame keeps the 28px symbol (its default `--frame-brand-size`) at the rail-centred x in both states
  (`shell.md` § Bar).
- `ConsoleNav` is SCFD's flow from source to subscriber -- Home, Collect, Deliver, System -- full or as an icon rail,
  where labels stay for assistive technology and as tooltips; it keeps links to the last source and pipeline in the
  workspace. Home's section has no label, so no heading row in either state: its icons and the ones below hold their
  place when the sidebar collapses.
- `PhoneNav` is a bottom bar with Home, Sources, Pipelines and Subjects and a More tab that opens a bottom sheet holding
  the full sidebar, so every other page stays reachable. A destination whose sidebar label would be cut there gives a
  `phoneLabel` ("Sources" for "Content sources"). The frame places the bar below the scrolling region and drops
  the sidebar toggle and drawer on phones.
- `ScfdLogo` draws the logo inline from the vector master: the Relay symbol and, unless `compact`, the lettering beside
  it. The symbol is one element in one square frame in both forms, so the sidebar's rail and its open row draw it
  unmoved and opening only reveals the lettering (`shell.md` § Bar). The root's height sizes both: the lettering's box
  is the lockup's lettering at the symbol's scale and as tall as the symbol's frame, starting at the frame's right edge,
  so the pair keeps the lockup's proportions and spacing. The root sets `--scfd-ink` and `--scfd-accent` per theme.
- `SignedOutScreen` draws the logo at 38px, as large as the 28px-high horizontal logo did.
- `ConsoleSession` shows the frame while the session is connected and the signed-out screen, outside the frame, while not.
  Its sign-in link returns to the page the reader was on, filters included, taken when the session ended.

## Console panels

- Every read has one `ReadState`: `loading`, `ready`, `stale` (the last refresh failed, the last good value stays),
  `unavailable` (it never answered) or `missing` (there is nothing to read). A panel says "none" only when `isReadKnown`
  is true (`ready` or `stale`), so a slow or failed read never shows as an empty list, a zero or a removed item.
- `ReadFailure` is the one way a failed read shows: "The pipelines could not be loaded.", or "... could not be refreshed.
  This is the last good read.", with a **Retry** that reads again. It draws nothing while the read is loading or good. A
  view that needs several reads joins them with `combinedState`. A list paged by `useLoadMore` keeps the SDK's
  `DataRegion`, which has its own failed state and Retry.
- A source whose package this host has not loaded (`isAvailable: false`) reads **Not available**, with "This host has not
  loaded the package that reads this source. Collected posts stay readable." (`ContentSourcePresentation`). It counts as
  neither running nor needing attention. Its posts, runs and settings stay readable and an operator can still edit its
  pipelines and settings, but nothing of it runs: every run control shown is disabled beside that reason. A run it left
  queued or running reads "not available" in place of waiting or reading, and no next run shows. `PipelinesPanel` also
  shows none until the overview has been read.
- `HomePanel` shows `—` for a figure until its read answers and when the read failed. A failed read says so on its own
  card.
- Each source `HomePanel` lists as needing attention says why: its last collection, linked to the run when it stopped
  short, then a reading pause, a state it cannot be read in, and its failures in a row. A latest collection is toned by
  how it ended and opens its run.
- The active subscriptions card opens Subscribers. It counts every active subscription and names what they follow:
  sections, and selections by tag, keyword or selector.
- The runs `HomePanel` reads span every section, so they need the sections too: loading until each section's runs
  answered once, unavailable when the sections or one section's runs never could be read.
- `PipelinesPanel` is one row per section of the open workspace: its name and source, a chip per stage toned by that
  stage's own latest run, and the Last run cell. A stage's pipeline goes by its initials in the chips and cells, its full
  name in their tooltips and accessible names. A chip also wears its run's mark (`RunMarks`), so its colour is not alone
  in saying how the run stands. The marks are those of a canvas step (`FlowNodeMarks`), which a run's log takes too;
  partial, interrupted and paused share one, as they share a tone. The SDK `InertPill` looks for its `leading` slot
  once, so a chip that gains a mark is keyed as a new pill.
- The Last run cell holds what shows at every width: the run in flight with its facts (`RunFacts`: when it ran, how
  long, what queued it, what it did), the section's state, an auto-off with its reason and its run, and how the run
  history read (loading, failed with a retry, stale).
- A section needs attention when a stage's latest run, or its newest run of any kind, needs an operator's eye by
  `isFailedRun`, or when its schedules turned off after failed runs. The filters sit in one strip: the search, the pill
  group, then the `N of M` summary that clears them. The search and the pill are kept in the address (`q`, `filter`).
- `isActiveRun` and `activeRun` (`ConsoleFormat`) are the one place that says which runs still go on: queued, running and
  paused. A paused run waits for the provider and can be stopped like the others.
- `PipelineDiscoveries` lists a section's previewed posts a page at a time, filtered by state, the newest found first.
  The state is kept in the address (`status`), as the stage of a pipeline's run history is on Logs (`stage`); a run
  opened from that history keeps its stage (`filter` of the place).
  Previous and Next move by the server's cursor, so a run that writes between two pages repeats and skips no row; a
  filter or section change starts at the first page. From `md` up it is a
  table; below it the SDK `Table` stacks each row into a labelled card. A row names its post (`Untitled post` when the
  preview carried no title) with its stated publication, the catalog page it was seen on, when it was last seen (the
  exact time, its age on hover) and its state as a toned pill; a pending post also says when its next capture is due.
  The post and catalog links open only http(s) addresses; any other address shows as plain text.
- `runCountParts` (`PipelineActivity`) prints a run's counts by its stage, one fact each: Post Preview Capture
  `5 pages · 23 found`, Post FollowUp Capture `4 captured · 2 unchanged`, Post Content Processing
  `4 processed · 2 unchanged`, a legacy collection `4 new of 23 found · 2 updated` (`2 updated` only when it changed
  posts it had); then `3 failed` when items failed. `withReason` appends why the run stopped when that says more than
  its status: `page limit`, `rate limited`.
- A value of a newer server, such as a run's kind or a source's state, reads as its own code in words (`workLabelOf`,
  `wordsOfCode`), so a page drawn by an older console never breaks on it.
- `/runs/{id}` names a run alone. `RunAddressPanel` finds it and opens its page, `/pipelines/{id}/runs/{runId}`, in place
  of itself (`navigation.go` with `isReplacing`), so Back leads to the page before; an unknown run says so there.
- `RunAuditPanel` is a run's log: its facts, what each step did over the whole run (`RunStepTotals`), every attempt, and
  the steps of the chosen one, the latest at first.
- A run's kind reads lowercase in a sentence and by the stage's initials when `compact` suits a row, a cell or a chip;
  a kind without initials keeps its lowercase words either way, and a legacy full collection is `collection`. Headings
  and sentences keep the full pipeline name.
- A Post FollowUp Capture stage runs as often as every 15 seconds, so its interval is set in seconds; every other kind
  sets minutes, at least 5.
- Running, stopping, pausing and editing a pipeline is the operator's: on a tenant session `can` refuses `pipelines:run`
  and `pipelines:manage` whatever the scopes, so every panel shows a tenant the same facts with no control.
- `AvailableContentSources` (Collect › Available) lists the registered sources this instance has not turned on -- never
  turned on, or turned off -- under Events and Listings, as cards or rows, with search and **Turn on** on each. It reads
  the instance's catalog when it opens and again after every switch, never on the workspace refresh. The host owns the
  Cards | Rows choice and passes it as `view`. The filter bar is one strip: the search, kept in the address (`q`), then
  the filter summary -- `3 of 12 sources`, the icon-only refresh that reads the catalog again, and clear, which empties
  the search.
- `AvailableContentSourceItem` shows how the source is read, its name, whether it collects events or listings, its
  addresses and channels, and **Turn on**; an entry that was turned off adds the day it was and a link to each source it
  set up, whose posts and settings stay. Its pill is lowercase like every pill label; its heading keeps the capital
  (`AvailableContentSourceWords`).
- `ContentPublisherSection` is a publisher's sources under a minimal separator -- its name, how many it shows and a fold
  control, then a rule -- as a three-column grid of cards or one bordered list of rows. The publisher's figures live on
  its tile above, not here. With a lone `Other` section the separator goes too (`isBare`): the sources stand alone,
  never folded.
- `ContentPublisherTile` draws a publisher as Wheelhouse draws a workspace: its name and source count, its description,
  how its sources are read, one pill for what their last collections found and their 14-day chart. The whole card is
  one button that scrolls to the publisher's sources below; a publisher has no page of its own.
- `ContentPublishersDialog` lists the publishers whose channels or branches are sources, with how many sources each holds.
  It is read-only: the startup sync stores publishers and files each source under one.
- `ContentSourceCard` draws a source as Wheelhouse draws a product: how it is read, its name and state, one pill for the
  last collection -- when it ran and what it found -- and the 14-day chart of new posts at the bottom right. The whole
  card opens the source through its name's stretched link.
- `ContentSourceAvatar` is a brand tile showing who publishes the source: a website shows its own favicon, then its
  publisher's; Telegram, Instagram and the rest show the publisher's brand favicon, as their own picture is the
  channel's. With no favicon to show -- no copy stored, or one that failed to load -- the tile shows the name's initial.
  The tile is `aria-hidden`, for the source's type is named elsewhere; its default slot draws an overlay over the tile,
  clipped to its rounded corners.

## Source page filters and activity

- `ContentSourceFilterBar` is shared by the Posts and Processed tabs and fed by each tab's query. Its row: search · `type`
  pills · the sort pills (Posted · Collected · Deleted) · the tab's `#actions` (Refresh) · FilterSummary. The summary's
  filters button opens the advanced panel under the row -- `section` pills, a `language` dropdown with pills inside,
  `availability` pills -- and applied advanced values show as removable pills. Clear empties the search and every
  filter; the sort stays.
- The search, filters and sort are kept in the address (`q`, `type`, `section`, `language`, `availability`, `sort`), and
  no other key is touched.
- The row wraps; `type` turns into a dropdown with its pills inside when the strip is narrower than its pills need,
  measured on the strip itself, never by device. `RowWithoutTypes` (924) is the row without the type pills, measured at
  1440 and 2560 (2026-11-28): the search at its 15rem floor (240), the sort pills (312), Refresh and the summary (301 on
  Posts, 334 on Processed), three 10px gaps and the pill track's 8px padding. One type pill with its count measures
  86-101px, so `TypePillWidth` is 100 each. Below the sum the pills turn into the dropdown, so the row stays one line:
  at 1440 (a 1118px strip) five types take the dropdown.
- Touch on the bar is iterated at desktop width only for now (`widths-automated.md` § iterate a redesign at desktop
  width); the touch pass runs once the design settles.
- `ContentSourceFilterPills` is a pill group for a filter bar, multi-value or single (the sort, or a list's one facet).
  Each pill names its option, with its count when it has one; an option no item would match stays, its icon dimmed, so
  the strip never reflows as counts change. Its words are never dimmed: a person can still choose it, so they keep
  4.5:1. An option without a count shows a small pulsing stand-in while `isCounting` says the counts are still on their
  way, so a list that has not loaded yet never reads as zero.
- Its layout: one rounded field-height track, like a segmented control, with smaller option pills inset 4px from its
  outer edge on every side (1px border + 3px padding around a 32px pill in the 40px track) and 4px apart. An option has
  no border of its own: ghost and muted at rest, filled when selected. The pills never wrap and the track never grows
  past its strip: when the strip is narrower than the pills (the sort group at 320px), the track shrinks to it and its
  pills scroll sideways inside it, the edge with more to scroll to fading out, so the page never scrolls sideways. A bar
  may still swap a wide group for its dropdown before that.
- Touch: the track grows to 44px like the fields beside it and the pills to 36px (`data-touch-change="filter-pills"`,
  `min-height` only), so the inset stays 4px. Each pill's 44px hit area reaches the track's edge, and
  `--coarse-hit-gap-x` (the 4px gap plus two 1px borders) keeps it off its neighbours'.
- `ContentSourceActivityGrid` draws the cells in `CalendarHeatmap`. Hovering or focusing a day shows its card, the date over
  one line per figure; a click opens the Runs tab on that day. On a touch screen a tap shows the card, held open, and
  its Open button opens the day the same way. The grid scrolls sideways inside the card on a narrow screen and opens on
  the newest week; the key under it reads its fills from the SDK grid's own table. Without a summary it says why: still
  loading, or a failed read with a Retry that asks the Overview to read again.
- `ContentSourceActivityCells` makes a cell of every day of the window, oldest first: a day the summary omits is empty and
  named by its date alone, so every day reads the same way; a summary day outside the window or with a malformed date is
  left out. A cell's card is the date as the heading, then one line per figure (`ActivityCell`), and its label reads
  `28 Nov · 3 post preview capture · 5 post followup capture · 10 post content processing · 1 failed · +40 new`.
- The terciles are the counts at one third and two thirds of the days that have new posts, smallest first; nothing when no
  day has a new post. The panel's heading line is the window's totals, the window first since every count covers it:
  `24 weeks · 442 runs · 15 failed · 1,901 new posts`; a window without a failed run leaves out the failed count. The
  weeks are those the window reaches into, and the grid's label names the same window's first and last day. Ten weeks is
  the least, which fits a 375px phone without a sideways scroll, and then the window starts on a Monday.

## Post facts and pills

- `ListingCardFacts`: the Posts card shows the price and the listing's general category, `real estate`, and leaves out
  the place and the offer, for publishers often submit the form's default address and pick rent or sale wrongly. A row
  shows the category beside the price; the grid card shows it on its photo instead. A `processed` card keeps the offer,
  the district and city and the map links, and adds the parsed property facts.
- Every fact is the SDK pill at `md` in the `variant` the caller picks. Every icon, the price's currency glyph or code
  included, sits in the pill's leading slot at the SDK's icon size; the label holds only words. The price keeps its
  amount and `/ per` in one row (`data-pill-row`) so each part truncates, with the full value in the pill's `title`.
- `ListingPostFacts` draws the unit, the building and its finish, one panel per feature group, the description and the
  values needing review, with no wrapper of their own, so the page's grid places each one. The offer is
  `ListingOfferPanel` and the place the page's own Place panel. That panel links a venue's line to the maps
  (`MapLinks`); a listing's parsed place stays text, being too imprecise for a map search.
- The general category exists only for housing, and publishers do not get it wrong as they do rent or sale
  (`ListingWords`). A capture's listing is stored unvalidated, so a key the contract types as text can hold any JSON
  value: a non-empty string reads as itself, a number as its digits, anything else as unstated.
- The card's price is one stated amount with a known currency, or `Negotiable` for a price with no number. A range or a
  "from" price, and an amount with no currency, stay off the card; the post page keeps them.
- `PostPills` shows a post's source or section, language and removal state; the detail page can also supply a kind.
  `onImage` draws them in frost for a card's blurred panel; `tone` overrides it, as `tint` for a card's top-start row
  over the photo. `compact` writes the language as its code. A card keeps its pills on one line; `wrap` lets the detail
  page's row break instead, so a narrow screen never squeezes the section and source pills down to their padding.
- `PostLabels` names the labels every shown card would repeat, so the card drops them: those of a filter with exactly one
  value selected. A filter with no value or several values states nothing, since the label still tells the cards apart;
  a search, a range or a period is not there at all, because a card's own value is finer than the filter.
- `PillIcon` draws a `lucide-vue-next` component through the SDK `Icon`, so every pill glyph (`PostGlyphs`) takes the one
  icon stroke; a glyph is never pasted as a path. A post's kind glyph is `event`, `article`, an `offer` on a
  marketplace, else the catch-all dots; the kind is the adapter's own word, so any text is accepted and an unknown one
  gets the catch-all. A section's glyph is read from the topic its name carries (exhibitions, fashion, theatre,
  concerts, events), for the adapter's section list carries a name only; any other name gets the folder.
- `PostPanel`'s wide layout is the main column (photos, then the facts) beside a 22rem side column that spans both rows;
  the second row takes the side column's extra height, so the facts follow the photos directly.
- `CaptureProcessingRow` shows the provider's mark (a reader's glyph when no model answered), the processor and its
  model, when it ran and its run; its fields with the captured statements behind them, the raw output and the capture
  identifiers fold into a block below.
- `LastPostFollowUpCaptureIcon` shows the collection icon for every past run: its outcome lives in the tone and the
  tooltip, since an outcome icon beside the age reads as part of it (`⊖ 1 day`).

## Controls

- `KnobButton` is one pill-shaped track, 42px high, with a 34px round knob inside, 4px from its edge, that slides
  between the start and the end in 200ms (at once under reduced motion). The words and their icon centre in the space
  beside the knob and truncate when they do not fit.
- The track shows the state and the knob the action: `tone` styles the track -- slightly lit (`on`) while on, plain
  (`off`) while off, dimmed further when disabled -- and `knobTone` the knob -- lit `solid` when it can be pressed, `off`
  when it cannot, dimmed with its switch. The `knob` slot is the knob's icon, drawn for every tone.
- `isLoading` spins the knob in place of the icon and marks the control busy; `isDisabled` dims and greys the whole
  control and stops its clicks; `readonly` draws the same look as a plain box with no action. When an `aria-label` names
  the control, its words describe it. Under a coarse pointer the hit area grows 4px on every side.
- `NewPostsBars` is one target, not one per bar -- 14 bars cannot each be 44px wide on a phone -- so it is a single tab
  stop; the pointer, a tap or the arrow keys pick the day. Under a coarse pointer an invisible pseudo-element stretches
  its hit area to at least 44px high while the strip keeps its drawn height, so the layout does not move: `-inset-y-2`
  lifts the default 28px to 44px, and another height sets its own.
- `OpenOriginalButton` with a safe web address is a link whose tooltip reads `Open the original`, adding that the last
  check could not confirm the post when it is `suspect`. With none, and the words saying why in `unavailable`, it is a
  dashed, dimmed mark with that reason as its tooltip and accessible name; with neither it draws nothing. The caller
  places it: `class`, such as `absolute top-3 right-3`, falls through to the control itself. It reaches 44px on a coarse
  pointer.
- `BackLink` is muted above the page header, names the place it returns to (`Posts of Afisha.uz`, `All subjects`) and
  has a visible focus ring for the keyboard.
- `src/to-extract/presentation/` holds the generic pieces bound for the SDK, in its folders: `CalendarHeatmap`,
  `ChoicePicker`, `TooltipLines`, `UseScrollEdges`, `OverMediaStyle` and `MediaCardCarouselControls`. `presentation.md`
  there says where each goes and what the SDK has already. A named choice is a `ChoicePicker` built from its options
  list; a tooltip of several facts is `TooltipLines`, one fact per line in its tone.
- `CalendarHeatmap` is an SDK extraction candidate: the SDK's `HeatmapCalendarGrid` (`@wod-sdk-beta/fe/presentation/display`)
  copied from `fe-v0.0.77`, with a `tooltip` slot that renders each day as a card and a finger's tap that shows the card,
  held open for its buttons, instead of choosing the day. It is generic, no product term inside; once it looks right it
  moves into the SDK grid and this file goes. The contract and the delta: `CalendarHeatmap.spec.md`.
- Every day's tone, level, mark, split and label come from `cells`; the grid holds no rule of its own. Without the slot
  the label shows, and a tap chooses the day, as in the SDK grid. A mouse or the keyboard shows the card while it hovers
  or focuses a day, and a click chooses the day; a finger's tap shows it held open and chooses nothing, so the card's own
  buttons act.
- A press outside the grid and the card hides the tooltip: on a touch screen a tap elsewhere moves no focus, and a press
  on the card's own buttons must reach them.
- `cells` stays declared-required, so Vue still warns when it is missing, but an absent value draws the empty range
  rather than throwing in the walk.
- `CalendarHeatmapDate` is an interface rather than an alias of the SDK grid's `Temporal.PlainDate`, so the published
  declarations name it here: this package has no `temporal-polyfill` dependency to name the Temporal type through.

## Console components

Areas, in page order: [Source page layout](#source-page-layout) · [Source header](#source-header) ·
[Sources gallery and words](#sources-gallery-and-words) · [Source tabs](#source-tabs) ·
[Source tab data](#source-tab-data) · [Processed post page](#processed-post-page) ·
[Console session](#console-session) · [Source categories and tiles](#source-categories-and-tiles) ·
[Subjects and subscribers](#subjects-and-subscribers).

### Source page layout

- `ContentSourcePanel` is one source on its own page, as Wheelhouse opens a product: the header card over the Overview, Posts
  (what the source gave), Processed (what the AI made of it), Pipelines, Runs and, for operators,
  Settings tabs. A tab label carries no count -- each tab counts in its own filter summary. Each tab is its own place,
  `/sources/{id}/{tab}`, so a change goes through the host app's router.
- Each tab of a source and each view of a pipeline is a chunk of its own (`ContentSourceViews`, `PipelineViews`): the open
  one loads beside the page's first reads, the others and the details of a canvas's node once the browser is idle. A tab
  still loading holds a place as tall as the screen (`lazyView`), so nothing above it moves. One that did not load says
  so, and **Retry** reloads the page, since a browser keeps a failed chunk until then. Before the reload it fetches the
  preloaded files once, or Safari keeps the failure over the reload too. A new tab joins the loaders in those files.
- The tab strip scrolls sideways on a narrow screen and fades the edge with more tabs; labels drop to `text-xs` on a
  phone. The open tab is centred by setting the strip's own `scrollLeft` from the tab's offset in it (the strip is its
  offset parent), never `scrollIntoView`, so the page does not scroll. Centre again when the strip changes width (a
  turned phone, a scrollbar coming or going): the offset set at mount was measured against the old width and left an end
  tab such as Runs off its place.
- From tablets up `LockedHeadLayout` locks the page (§ Shell): main never scrolls, and the head neither moves nor paints
  a fill. The layout's body is the open tab's scroll region, so the router restores it per tab and the tabs' loaders
  find it as their scroller. On a phone the page scrolls in main: the head's box dissolves (`phone:contents`), the
  banner scrolls away, and the tab row sticks under the app bar on the page background.
- While locked, main carries `data-page-locked` and the classes key on it (`in-data-page-locked:`), not on a breakpoint,
  so they hold exactly while the frame locks and the page column needs no measuring. Write the classes whole --
  Tailwind reads them from the built package.
- The banner, the tabs and the filter bar are one sticky stack, spaced by `bannerCard.md` § Sticky stack spacing
  (`ContentSourceHeadStyles`). Root: a column 20px apart, which spaces the head from the body and, on a phone where the
  head's box dissolves, the banner from the tab row; the page (the tabs' root around the layout) takes the height the
  layout's column leaves it, so the layout can fill it.
- Tab row: in the locked head from tablets up, sticking on its own on the page background on a phone. It ends at the
  strip's border with no padding under it -- a band there would stick with it and cover the rows beneath; the 12px above
  it fills the gap to the app bar while stuck.
- Body: starts right at the tab row's border (its margin cancels the root's 20px gap) and reaches 4px past the column
  on each side, padded back, so focus rings at the edges are not clipped. It keeps no top padding: a sticky child pins
  at a scroller's padding edge, so a top padding would show rows passing above the filter bar.
- While locked the 40px page end (`AppLayout`'s `pb-10`, dropped while locked) sits inside the body, above the frame's
  own end padding. Set it on the panel, not in the layout's `bodyClass`, where the base `pb-10` merges with the frame's
  `sm:pb-6 xl:pb-8` and loses.
- Panel, the body's one child: a tab with no filter bar starts 20px under the tabs, as a padding that scrolls away with
  it; a tab whose filter bar (`data-source-filter-bar`) comes first starts at the border, since the bar holds its own
  space.
- Filter bar: first in its tab. From tablets up it starts at the body's top edge and sticks at once; on a phone it
  sticks under the tab row's border. It keeps the page background as rows scroll under it, and 12px above and below its
  controls inside its own fill, so the gap is the same at rest and stuck; its margin cancels the tab column's 16px gap.
  It is a size container (`@container`), so its summary reads `12 / 88` once the bar is under 300px wide. On a phone it
  is never taller than the page between the frame's two bars, so an open filter panel scrolls inside itself; a sticky bar
  taller than the page would keep its lower filters out of reach.
- The `N new` pill sticks under the open tab's filter bar (under the tab row too on a phone); its sticky `top` is
  important, as it overrides the pill's own `top-2`. `ContentSourcePanel` measures the drawn heights of the tab row and the
  open tab's filter bar into variables for them, the bar once its tab's code is here; a part with no box measures 0 and
  sets no variable.
- `SourceSticky.browser.ts` measures the stack on a desktop and a phone: what stays while the tab scrolls, and the
  space between its parts.

### Source header

- `ContentSourceHeader` names the source above its tabs in one compact strip at every width: a 40px `ContentSourceAvatar`, the
  name trimmed to one line (its `title` holds the full name) with the state as words under it, the 7-day trend, the
  last collection as read-only text and the run control, a toggle-shaped `KnobButton`, each with a tooltip. It has no
  type or publisher pill and no type watermark: the breadcrumb shows the type's icon and names the publisher, and screen
  readers get the type from the state line.
- `ContentSourceHeaderHealth` draws the state line, `ContentSourceHeaderReading` the last collection and
  `ContentSourceHeaderRun` the run control; the header keeps the identity, the trend and the layout, and passes each the
  source and the current time.
- The avatar links to the source's home page and, on hover or keyboard focus, shows an open-external icon over a tinted
  tile. Touch: the tile stays hidden, since a tap opens the page at once; the avatar reaches 48px through its own
  `after:-inset-1`.
- It lays itself out by its own width (`@container/source`), so a split pane narrows it as a phone does. Below 34rem the
  identity sits top-left with the trend under it and the last collection and the run control stack in a right column,
  equal in width, at least 148px (120px below 20rem, where a control's words trim to one line with the full words in
  their `title`). Below 24rem, a phone, the identity takes the whole first row, so the name is not cut beside them, and
  the trend and the controls share the second. From 34rem everything sits on one row -- identity, the trend 32px after
  it, free space, the two still stacked at the end; from 48rem they sit side by side. A control is at most 176px wide,
  224px from 38rem, and on a phone no wider than the trend leaves it, so longer words trim and never run over the trend.
- Its inset is even on all four sides: 16px, 12px below 20rem and 24px from 30rem, except from 34rem up -- the one-row
  band (tablets) and the desktop strip -- which keeps 24px left and right but 16px top and bottom.
- The trend is the last 7 days of new posts as bars (tap or hover reads a day) with the 7-day total over "last 7 days"
  beside them, centred against the bars as the name and state sit beside the avatar; it hides below 14rem, and below
  20rem the total stands without its words, which have no room beside the run control. The bars are as tall as the avatar
  (40px), so sharing a row their baseline is level with its bottom.
- The state line's tooltip holds one fact per line, empty while the source reads normally. What holds the source back: a
  pause that still lasts, with why and until when; the newest refusal, with when it came, unless a later successful
  collection outdates it; the failures in a row. The runs: one in flight; else the last successful collection (when,
  what it gave), then the latest run when it did not succeed, how it ended in warning text, or destructive for a
  failure.
- The last collection's words show a run in flight ("running", "queued", "paused"), else the age of the last successful --
  completed or partial -- run ("3 h"), or "no collection yet" before the first success; red when the latest run failed, else warning
  while the age shows and the next run is late, as the source falls behind. The tooltip adds the latest run when it did
  not succeed. The console offers no way to turn a source on or off here.
- The run control runs a collection, one per collected section. Idle, its knob sits at the start with a fast-forward
  icon by the next run's words, or by "run now" with no clock when nothing is scheduled; the knob is filled when the
  run is due and the words read "due", then "due · 4 min late" from a minute late on, the late minutes ticking
  (`nextPostFollowUpCaptureWords`). `nextRunTiming` tones words and icon: muted by a clock while scheduled, info by an
  hourglass once due, warning by an alert clock from 15 minutes late on -- when the last collection's age turns
  warning too; red stays for failures.
- Starting spins the knob, then moves it to the end with a stop square by "running" ("queued" while every run waits,
  "paused" when none runs and one waits for the provider). A run at work adds how long it has lasted from its first full
  minute on, "running · 3 min", moving with the console's clock (`lastedOf`); a run that waits, or whose start is not
  loaded, adds nothing. Where both do not fit the status gives way to the time, and the `title` has them in full. A
  press there stops every run of the source and the knob slides back. The runs it holds are the source's active ones
  (`isActiveRun`), each with its status: those loaded for its
  sections, and its last collection while that is active and the loaded runs do not hold it (`stopContentSourceRuns`,
  § Console session).
- A change the server refuses is shown on the control, announced, and never as a notice: a refused start turns the run control red,
  "couldn't start", until the next press tries again; a refused stop keeps the knob at the end, red with an alert,
  "couldn't stop", for 4 seconds. Only a started run that later fails is reported, by the session.
- A start or stop that got no answer is no refusal: the control claims no failure, and the session says in a notice that
  the result is unknown (§ Console session).
- A source that is not active keeps its last collection and names its state. The run control is dimmed and disabled and says
  why, unless a run still goes on. Without permission to run the source, the control still shows the next run.

### Sources gallery and words

- `ContentSourcesGallery` is the Sources page built as Wheelhouse's Products page (tiles, sections and the rest in
  § Console panels). Search and the state filters narrow both the tiles and the sections; a narrowed page keeps only the
  publishers with a match. Sources of no publisher come last, under `Other`; a page with a single named publisher
  keeps its heading above the sources.
- The state pills are All, Running, Needs attention, Idle, Manual or disabled and Never collected -- no successful
  collection yet, as a card's `no collection yet` says it, whether or not a run was tried.
- Its filter bar wraps at every width: the search, the `Active only` pill, Publishers and the filter summary --
  `12 of 40 sources`, the icon-only refresh, and clear, which empties the search, the state and `Active only` -- then the
  state pills on a line of their own, so a longer count never moves them. Each pill group stands in its own track: one
  the line has no room for moves to the next line whole, and only a group wider than a line scrolls sideways. The summary
  gives its compact actions separate 36 × 44px touch targets.
- `ContentSourceIcon` is never a tab stop: its glyph is read-only, a 13px target a finger cannot hit, often inside a link.
  A screen reader gets its `sr-only` label and a mouse the tooltip.
- `SomIcon` draws the Uzbek so'm, which has no Unicode currency sign and no Lucide glyph: an S crossed by one horizontal
  bar, unlike the dollar's vertical stroke. It sits on Lucide's 24-unit grid with its stroke, beside `DollarSign`,
  `Euro` and `RussianRuble`, and takes the icon adapter shape (a numeric `size` plus SVG attributes), so the SDK `Icon`
  decides whether it is decorative or labelled.
- The Sources area's words are made in one file per concern -- `ContentSourceWords` (sources), `DateWords`, `RunWords`,
  `StopReasonWords`, `CollectionScheduleWords`, `OverviewWords` and `RevisionWords`; every engine term is turned into the
  screen vocabulary there (§ Workspace) before it reaches the screen.
- Generic formatting (ages, spans, dates, time units) is staged for the fe sdk in `src/to-extract` (`to-extract.md`); the
  word files pass it their English words, `en-GB` and the viewer's time zone.
- An attention row's fact is one problem in one line, without its section, which heads the row's group: `Post Preview
  Capture failed · rate limited`, `Post FollowUp Capture backlog · 12 queued · 3 failed`, `3 failures in a row`,
  `Reading is paused · rate limited`. A backlog names its failed items only when there are some.
- A reason that says the same as the status is dropped (`cancelled · cancelled`); a `partial` run's `pageLimit` reads
  `page limit`. The last collection's ending shows only when it stopped short (`partial · page limit`), nothing for a
  clean one. The last-collection pill reads `3 h · 4 new`: its icon says `last collection`, `new` counts the posts never
  seen before, and a last label names every ending but a clean one (`partial`, `failed`, `interrupted`, `cancelled`). A
  run still going shows its state alone (`running`, `paused`), since its counts are not final.
- A run's duration, from its start to its end: `took 40 s`, `took 4 min`, `took 1 h 5 min`; nothing until both times are
  known. Elapsed time for an icon-led label counts completed units from minutes through calendar months and years.
- A date stated without a time (`2026-12-23`) is that day for every viewer, whatever their time zone. Its age counts whole
  days, `today` first, never hours nobody stated.
- A next run stands `scheduled` while its time is ahead or unknown, `due` once it has passed, `late` from 15 minutes
  past. Its compact words (`nextPostFollowUpCaptureWords`) round the next scheduled time up to the next minute, hour or
  day; once it has passed they read `due`, and `due · 4 min late` from a minute late on.
- An image address the console may draw is a public web address or an inline raster or SVG image; anything else --
  another scheme, embedded credentials, an unreadable value -- gives nothing, so no image block shows.
- The filter summary's words on the source lists (Sources, Available) are `12 of 40 sources`, `12 / 40` when narrow;
  the clear and filters names stay the SDK's.
- An event's dates as the card writes them: one day `21 Nov`, a range in one month `21–23 Nov`, across months
  `28 Nov – 2 Dec`. A year appears only when it is not the current one, once, at the end. A range over New Year of under
  twelve months writes no start year, since the order of the months gives it: `30 Dec – 1 Jan 2027`, or `30 Dec – 1 Jan`
  when the end is this year; only a range longer than a year writes both. A month-only start reads `Nov`; an end before
  the start, or with no day, is ignored; text that names no date gives nothing. The days are read from the stated text,
  never shifted into the viewer's time zone.
- Whether an event the post states is still on: `ongoing` from its start to its end, `finished` after its end; with no
  stated end it says nothing, since a start alone cannot tell a one-evening show from a month-long exhibition.
- A stacked tooltip carries one fact per line: a `muted` line names the control's action, a `warning` or `danger` one a
  run that did not succeed.

### Source tabs

- `ContentSourceOverviewTab` answers "is this source healthy, and does it need me?". From 64rem it is a main column
  (Categories, then Activity) beside a 22rem side column holding Attention, as the post page is; narrower, one column,
  Attention first. Each section's stages now and next live on the Pipelines tab.
- Attention (`ContentSourceSummary`) lists only the problems that need action, each with the tab that owns it, or one muted
  line when nothing does. The source-wide rows come first, with no heading: the worker, the host's pause and refusal,
  the runs needing attention and any row without a section. Then one group per section, its label once as the heading
  and its rows without it. Groups go worst severity first, then newest first, rows within a group the same; the
  worker-off row leads the warnings since it holds every queued run back, and ties keep the server's order.
- The Overview reads its summary only while the tab is open, and again whenever a section's last run changes
  (§ Source tab data).
- `ContentSourcePostsTab` is the raw view: only what the source gave and its reader mapped, no AI tag or extraction -- those
  show on Processed. It is rows or cards under the shared `ContentSourceFilterBar`; the pool keeps posts of every kind and
  a subscriber receives only its matches. A post opens on its own page with its facts and revisions; revisions never
  show in the list.
- A card drops a pill a single-value filter, or the source's one language, already states. It is filled edge to edge by
  the post's first image, its text at the bottom where the blur fades into the image, and the publication and first
  collection ages share a line when they fit. Missing images show the source icon, failed ones an unavailable-image
  icon. A row's dates cell reads the two ages, each with its exact time on hover; the section and dates columns drop
  when the tab is narrower than 46rem. A post gone from its source says when it was removed (`goneAt`), here and on its
  page.
- A Posts card (`ContentSourcePostCard`) asks for the photo of its shown slide only. The two beside it follow once the
  reader hovers, touches or focuses the card or turns a slide, so a swipe meets a drawn photo. A drawn photo stays
  drawn, so a private copy is fetched once while the card is mounted.
- Posts pages load through `useLoadMore`: `Show more` once, then by scroll, which stays automatic across a filter, sort
  or search change. A new or finished collection, tab focus and a return to the tab refresh the head; new posts wait
  behind the `N new` pill while the reader is away from the top.
- Touch on Posts: a finger has no hover, so under `(hover: none)` a card's image arrows and photo dots show at rest
  (`data-touch-change="reveal"`, opacity only); the arrows keep their 32px look and reach 44px through
  `CoarseHitArea`. A card's date pills reach 44px, set 6px low: half their gap above, which keeps them off the title
  link, and the rest down to the card's foot, where the card's text box now ends so nothing clips it. Everything else
  looks as under a mouse at the same width.
- `ContentSourceProcessedTab` is what the AI passes made of the posts, one card per tagged post under the same filter bar;
  its summary counts the matches against every processed post. Pages load through `useLoadMore`, 30 to 90 cards at a
  time: the first page ends in `Show more`, and once pressed the grid loads on by scroll. The tab reads again when it
  opens and when the browser tab regains focus; it never polls.
- `ContentSourceRunsTab` lists a source's runs, newest first: when (the tooltip adds how long it took), which section with
  its stage's pipeline under it by initials, how it ended as a toned pill, and what it found by its stage -- pages and
  found posts for Post Preview Capture, captured or processed and unchanged items for the others -- with failed items in
  red and why it stopped; a failure's kind is a small label and its message its own sentence. A waiting or working run
  says so instead, as its counts are not final.
- The Runs pills narrow the list on the server to the runs that need attention or one section, and count the source's
  whole history. The last counts the server sent are kept across a filter change so the chips stay while the new page
  loads; until the first counts land the chips show a stand-in, not a zero. The filter summary counts the runs the pill
  matches against all of them and clears the pill back to All; the tab has no advanced filters, so no filters button.
  The pill is kept in the address (`filter`), beside the day.
- On desktop the Runs pills, the day tag and the count pill (its icon-only refresh inside) are one strip, the pills
  scrolling sideways when the strip is short; below desktop the strip wraps. A `day` (`?day=YYYY-MM-DD`, from the
  Overview's activity grid) narrows the read to the runs that finished on that UTC day, on top of the chip, and shows
  as a removable tag beside the summary; removing it, or clearing, drops it from the address.
- Runs pages load through `useLoadMore`; a run that starts or changes state in the console's session refreshes the head,
  and new runs wait behind the `N new` pill while the reader is away from the top.
- Touch on Runs: the table is a dense list (`data-touch-change="dense"`). In the card layout, below 46rem, a run's link
  is 44px high in itself, so opening a run does not depend on a finger finding the time pill. It, the section and the
  finding sit 4px apart: every hit area grows by half the gap only, so neighbours never overlap, and each keeps at least
  a 24px reach (WCAG 2.5.8 by spacing). The table's 48px rows leave room for the full
  44px. The stage's initials, a tooltip's focusable target right under the section link, widen to 44px and grow
  downward only, so they take nothing from the link above: the target is 24px high, 4px of it below their box. In the
  card layout the finding's targets sit 6px lower, under that reach.
- `ContentSourceSettingsTab`, for operators only, holds every section the adapter lists (collecting on or off, how often it
  is collected and checked for changes, where it stops), how the source is read (on or off and its model processing mode
  as text, its pace, and the pause, failures in a row and last refusal that hold it back), and its publisher and name as
  text.
  Catalog sections use the adapter's URLs; custom profiles use its URL schema and run bounds. A source its catalog
  entry set up also reads "Turned on for this instance" with **Turn off**, after a confirm naming every source the
  entry covers. A capture schedule the choices cannot name -- a calendar, an adaptive interval -- shows in its own words
  as the chosen option, and switching the section off and on keeps it.
- Settings is wide: the sections take the main column and Reading and Publisher stack in a 22rem column beside it, as
  the post page lays out its panels; narrow, everything stacks. Every panel is an SDK `Card` at the content padding
  step, and the panel's own padding insets the first and last columns. Keep `relative` on the head that turns sr-only on
  narrow panes: unanchored, it sits against the page root and makes the whole document scroll.
- `ContentSourceSections` uses section metadata only on a runtime that enforces its path. A label the adapter lists more
  than once, such as the same page in two languages, reads with its language (`Fashion · Russian`), so no two sections
  look alike.
- `ContentSourceProfilePipelines` runs and bounds the current source's saved publisher pipelines without creating
  schedules. On its own it is a content card; with `isFlat` it sits in a panel that already is one, so no card nests in
  a card.
- `ContentSourceImagePolicyPanel` configures the sizes the media worker generates for newly collected post photos and
  posters: each size an outlined tile with its plain name and its code (`s1`…`s5`) as small muted text beside it; a
  failed load offers **Retry**.

### Source tab data

- `UseContentSourcePostPages` reads a source's posts through `useLoadMore`: the search (250 ms debounce), the general
  multi-value filters and the sort select the collection, and a change resets it. Browsing is remembered per source
  when a post or another tab opens and comes back on return; the head refreshes on that return, on tab focus and when
  the source's last collection changes -- never on a timer.
- It takes getters, not the client's shallow ref: a shallow ref in the sources makes the watcher run on every change of
  `source()`, so each overview refresh would replay this switch and reset the list.
- A new or finished run refreshes the head -- the source's last collection, or any section's last run of any kind, so a
  finished Post Content Processing run refreshes the Processed tab too -- and the Overview's summary (§ Source tabs).
  The tabs watch the pool, which the run feed keeps fresh (§ Console session). The section key is one string, since a
  new array on each overview read would fire every time.
- `UseFilterAddress` (`src/to-extract/router/hooks`) keeps a page's filters in the address: `useTextFilterAddress` for
  filters of one value each (Available, Runs, Pipelines, Subjects, a pipeline's Logs and Discoveries), and
  `UseContentSourceFilterAddress` on top of it for the filter
  bar (keys in § Source page filters and activity). On mount an address holding any of the owned keys wins (a shared
  link, a reload, Back); otherwise the page's state -- a source's remembered browsing -- is written to it. A value the
  page does not know reads as not set. A choice is written at once, replacing the entry so the back button does not step
  through each click; the address changing (back, a link) is read back. Each side acts only when the other differs, so a
  write never reads itself back. `useConsoleAddress` says where: with a router in the host's `navigation.router` it goes
  through that router, without one through `history.replaceState` and `popstate`. Leaving the page removes the owned
  keys, so a sibling tab does not inherit them.
- `UseContentSourceImages` resolves only private source-asset paths through the authenticated client; public images keep
  their URLs. Its object URLs belong to the view and are revoked when its images, client or lifetime changes.
- `UseScrollEdges` (`src/to-extract/presentation/layout/scrollArea`) tracks whether a horizontally scrolling element has
  more to scroll to on its left and right, for edge cues. It re-reads on scroll, when the element or one of its children
  changes size, when children come or go, and on window resize. The edges are physical (left and right), for a
  left-to-right strip.

### Processed post page

- `ProcessedPostCard` opens the processed detail from the whole card. A listing shows its property facts on the cover,
  other posts their title and extraction summary; the details page carries the tags and evidence. The card's badge row
  sits over the photo or the source tile in `tint`, the detail header's in `outline`; the card always draws its dark
  panel, so that panel's pills stay `frost` with or without a photo. The detail page keeps the photo gallery in a
  bounded frame under the badges.
- `ProcessedPostPanel` shows the post as the AI passes read it, in full: every tag; the extraction with each field's
  value, how sure the answer is, its quotes from the post and its unsure flags; each processing pass with its final
  call and earlier attempts; the links to the captured post and the original. The tags and links sit below the header
  on a narrow page. A section the post has no data for does not show.
- `ExtractionRowWords` builds the extraction rows from a done answer: each extracted field as a label and a value, with
  the quotes the answer keeps behind it and its unsure flags attached. A field the answer left empty has no row;
  registration dates and rental terms come from the evidence alone, which carries their value; flags that name no row
  come back apart, so no flag is lost.
- The brand mark's tooltip has one line per answer, the pass named first -- `tags haiku-5-5 · …`,
  `event haiku-5-5 · …` -- then when the card was last answered, `answered 3 hours ago`.
- `ProviderMark` shows the answering AI brand, or the rule that tagged the post; its tooltip shows the recorded passes
  and metrics. With a `variant` it is a pill in a card's pill row -- the SDK pill's tint at its `md` height, as a
  circle; without one it is the `xl` circle of the pipeline and processing rows, a card fill and an edge.
- `ProcessingPasses` lists every pass that processed the post in one row shape (`ProcessingPassRow`): the AI passes
  (tags, extraction) with their final call and its earlier attempts, then the capture processors that read this
  source's captures of the post, each with its output. A processors read that failed says so.
- A pass row shows the mark of the provider that answered (a rule's glyph for a rule), the pass and its model, then the
  final call's start time, duration, cost, tokens, prompt and run. The pass's other calls -- a retry after a failure, an
  earlier re-run -- fold into a block with their outcome and cost.
- A pass SCFD gave up on (`isParked`: its 12th charged failure) wears the warning pill `Gave up after 12 tries`
  (`ParkedPassPill`) on the card, beside the page's Tags and Extraction and on its pass row. The console has no re-run, so
  the pill's tooltip names the last error and the host verb, `processing rerun --posts <id> --use-case <pass>`.
- `ProcessingPassWords` splits a capture processor's id into its parts: `rental-terms@2:anthropic/claude-haiku-5-5:prompt-3`
  names the schema, the route that answered and the prompt version; `saved-reading@1` names only the schema. It finds
  the call an answer came from: the one with the pass's inference id, else the newest that succeeded, else the newest
  call.
- `RunFacts` is the figures row every run surface shares: when it ran (when it was queued, until it starts), how long it
  took, what queued it and what it did. `to` links the time to the run; `compact` leaves out the requests.

### Console session

- `createScfdConsole` makes the console's shared session -- the connection, the pool and its data, and every mutation
  the panels run; call it from a component's setup, as `ScfdConsoleProvider` does. The provider shares one session with
  every SCFD panel inside; key it to start a fresh one.
- The session joins one store per area, each a file beside `ScfdConsole.ts` that holds its own state, writes and reset:
  `ConnectionStore`, `AccessStore` (operator and scopes), `ActionStore` (one write at a time, and its notices),
  `ContentSourcesStore`, `PipelinesStore`, `RunsStore`, `PostsStore`, `SubjectsStore` and `SubscribersStore`. A new
  read or action goes into its area's store and one line of `createScfdConsole`'s answer.
- Connecting loads the visible registry before the workspace shows, and the pool's first refresh takes that source list
  instead of asking for it again. A refused key or sign-in drops the client; any other
  failure keeps it, so `retryConnect` can try again without a reload.
- A console that connects with an API key learns from the source catalog whether the key operates SCFD: 401 and 403 say it
  does not; a 500 is past the access check, so it says the key does; any other failure fails the connect.
- `can(scope)` hides what the session may not do. `arePermissionsKnown` is false while nobody told the session's scopes:
  then the server decides, and the console promises nothing and offers no Register form.
- `ConsolePool` holds everything the console reads of the open workspace and keeps on screen, apart from the session's
  actions: one slot per list, each with its own state, so a list shows as soon as it arrives. Every read ends within 15
  seconds, as failed when it hangs. An answer that says the same as the one on screen keeps the old value, so a read
  that brings nothing new draws nothing (`createReadSlot`).
- A source's adapter metadata is read for the part of the page that shows it -- the source's header, its Pipelines and
  Settings tabs, a post -- through `useContentSourceCapabilities`, once per connection. Lists never ask for it: a
  section's name comes with its overview row (`label`, `locale`).
- The pool follows the client's `runFeed` (`RunFeedClient` in the kit) over one connection per console. By default it is
  the hub of [contract.md § Run feed](../architecture/contract.md#run-feed): a cookie session opens a WebSocket without
  negotiation; a console with an API key uses long polling, since a browser puts no header on a WebSocket. A client with
  its own `fetch` has no feed unless `createScfdClient` is given one, and a session that may not read runs opens none.
- While the feed is connected nothing is asked on a timer. A change of a run's status reads the four lists a run moves
  (runs, sources, pipelines, overviews); one whose status is on screen already moved only the run's counters and reads the
  runs and the overviews. Either way it is 250 ms after the first, once for all that arrive together, then at most every
  three seconds: 40 requests a minute while a run counts on, 80 under a steady stream of new and ended runs. A change that
  arrives during a read gets the next one.
- `useRunAudit` follows one run. A canvas and a run's log read the run, its attempts and its step sums when the feed names
  the run, at most once a second, and every five seconds in case the feed missed something. Without a feed a canvas polls
  every second and a log every four.
- The other lists (publishers, subscriptions, subscribers) and other operators' edits are read again when the browser tab
  is seen again and after every write. A hidden tab asks nothing. A failed read brings the timer back until one succeeds;
  one the server refused (401, 403) does not, since another try cannot change it. A list it forbids (403) is left out of
  the poll without a feed too, until the tab is seen again or somebody refreshes. `usePipelineStages`, which polls a
  pipeline's stages every four seconds, leaves refused ones alone the same way.
- The open Subscribers page reads the subscriptions every minute: no run tells that a subscriber read on, and without it
  the age of its last read would grow on screen while it reads.
- A scheduled slot with nothing to do moves its schedule on and starts no run, and neither does the end of a source's
  pause, so the feed does not tell of them. Once a loaded schedule's time or pause has passed, the four lists are read
  again, at most every 30 seconds. A schedule counts only while its source is on, available and active: no scheduler
  runs another, so its time would stay passed.
- The Runs tab reads its own pages, again after each change. When that read fails or is skipped, a row the pool knows
  further on (started, ended) takes the pool's state, so a finished run does not stay running there.
- Ages and pauses on screen move with the clock, not with a read: the pool's timer draws them again while the tab is
  seen (`ConsoleClock`), so a word that depends on the time takes `consoleNow()`.
- `consoleNow()` is the server's time: the kit reads each answer's `Date` header (`ServerClock`), keeping the difference
  from the device's clock once it passes 30 seconds -- half the finest unit on screen, far above the header's whole
  seconds. An answer a cache may have held (`Age`, or headers that let a browser reuse it) or one over 30 seconds on its
  way says nothing. A host on another origin must expose `Date` to CORS, else the device's clock stands.
- A device clock that is set while the console is open is noticed at the pool's next turn, which then reads the lists
  once for a new `Date`. The waits between reads are counted by `performance.now()`, which no such step moves.
- A lost connection says nothing to the user: the pool polls every five seconds, and at once when the tab is seen again,
  until the feed is back, then reads the four lists once to catch up. The feed tries again after about a second, then
  ever later, up to a minute; the waits start over once a connection held for a minute. A connection that goes silent,
  as after a sleep, counts as lost after 30 seconds without a word from the hub, so a finished run reads as running for
  about 35 seconds at the longest.
- A full refresh makes seven requests on every page, however many pipelines there are: 84 a minute while polling. One of
  them, `listRuns([])`, reads the newest runs of every pipeline and waits for no other list. A pipeline the answer holds
  no run of has none, and a failed read keeps every pipeline's last good rows. The read has one state, `runsState`, and
  one retry, `retryRuns()`, which reads all runs again.
- `refresh()` always reads afresh and cancels the refresh, the change read and the runs retry under way, so no answer
  from before a change lands after it, and it resolves once the fresh lists are on screen. The timer leaves a refresh
  under way alone.
  A pipeline a write answers with is kept at once, so the next edit builds on it even when the read after it fails.
- `ScfdConnectPanel` is the signed-out screen's card: Identity sign-in, the embedding app's message, or an API key form
  for a console that owns its connection. It shows while the session connects, too; a managed connection that failed
  for a reason other than access offers **Retry**.
- A mutation runs one at a time -- repeat clicks cannot issue duplicate requests -- and resolves `true` on success, after
  the refresh that shows it.
  `quiet` sends no success or failure notice, so the caller shows the outcome inline; a `success` function words the
  notice from the answer and sends none when it returns nothing.
- A write ends within 60 seconds. One with no answer by then, or whose connection dropped or gateway gave up (502,
  504), may have landed: the console says its result is unknown, even for a `quiet` caller, which hears `onUnanswered`
  rather than `onFailure`, and the pool is read back. A stage card also reads its stages again after such a Run now.
- Stage settings and stage runs write through `writeStage`, so `pending` lasts until the pool read them back: Settings
  writes a pipeline's schedules back whole. While no pipelines read has landed since, no schedule is written back.
- `setCatalogContentSourceTurnedOn` turns a catalog entry on or off for the instance: a `new` entry is set up first, so a
  failure keeps the entry as it was; `name` words the notice when the catalog is not loaded.
- `stopContentSourceRuns` cancels each active run of a source's sections, one after another, as one action --
  the loaded runs of its pipelines, and its last collection while that is active and not among them -- and resolves
  `true` once all stopped. `collectNow` queues the configured entry stage for each enabled section, including legacy
  capture.
- The session watches each run it starts: it reports one that ended failed or interrupted once, and forgets every run
  that ended, or that the loaded runs have lacked for `WatchMissingMs`.
- `setSectionCollecting`, on, gives a section nobody collects yet its own pipeline from the section's URL, never a typed
  one; an existing pipeline enables its capture and resumes. Off disables its capture schedule only, so the pipeline
  and its settings stay. On and off change nothing else of the schedule: a calendar or an adaptive interval stays. A new
  interval replaces both, since the service takes one mode at a time.
- A failed action or tab read (a next page, a head refresh) is one danger notice, once per failure episode; without a
  feedback bus the message lands in `failure`. A cancellation never notifies. A 401 notifies "Sign in or reconnect to
  continue." only for a connection the console owns: a managed one shows its host's sign-in screen instead.

### Source categories and tiles

- `SourceCategoriesPanel` shows a source's categories on its Overview: every section its reader lists, and any section a
  pipeline collects outside that list, as one tile each; a selected tile means the category is collected. A tap applies
  at once through the session, as the Settings switch does (`setSectionCollecting`).
- A tile shows the state it asked for while its call is on its way and falls back to the saved state when the call
  fails, which the session reports where the console shows every failed action. The tiles take no taps without the
  right to manage sections, while any change is pending, or while the source cannot be read; one this server's reader
  cannot start takes none either. A category its stages collect is on while its pipeline runs, and a tap pauses or
  resumes that pipeline, its stages kept.
- `UseContentSourceSectionRows` lists a source's sections as Settings and the Overview's Categories both do: every section
  the adapter lists, each with the pipeline that collects it, then any pipeline of the source that matches no listed
  section. Its `toggle` turns collecting on or off through the session and resolves `true` when saved; a section its
  stages collect turns off and on by pausing and resuming its pipeline.
- `ToggleTileGrid` is an on/off set of short labels as a grid of outlined tiles, one or two columns and never more.
  Each tile is a native button stating its state with `aria-pressed` and carrying its label alone, with no checkbox,
  radio or check ring: an unselected tile is a plain outlined cell, a selected one the primary tone -- a primary border
  doubled by a 1px ring, so selection never rests on fill colour alone, over a primary tint.
- A tap emits `toggle(value, on)`, `on` being the state the tile asks for; the grid holds no selection, so the parent
  applies the change and passes the new `modelValue` back. A tile in `pendingValues` shows a small spinner at its
  trailing edge, reads `aria-busy` and takes no taps until it leaves the list; `isDisabled` stops every tile, an
  option's own `isDisabled` that tile.
- Labels wrap inside their tile and display lowercase, as pill labels do; the option's own `label` is kept as given. An
  option's `code` shows after the label as small muted text, so every pointer type sees it, or below the label where the
  label's longest word needs the whole width, so no word breaks. Tab, Enter and Space reach
  and press the tiles; under a coarse pointer each hit area is at least 44px. The group's accessible name comes from
  the caller's `aria-label` or `aria-labelledby`.
- `ToggleTileGrid` is an SDK extraction candidate (dev-cycle Cycle 1): built here first, generic, and moved to
  `@wod-sdk-beta/fe` once the developer approves how it looks.

### Subjects and subscribers

- `SubjectsPanel` lists the subjects the open workspace's posts are about -- one event across its editions, one listing
  across its ads -- found by name, type and year, each with the years it ran and its predicted next run. Its calendar
  view lists the next twelve months' occurrences by month, predicted ones marked. The search, type, year and view are
  kept in the address. The server filters by all of them, so the panel filters nothing of its own. The list loads 100 at a
  time through `useLoadMore`, newest first, and keeps its pages while the calendar shows; its count says whether more
  subjects wait below. A search by name returns the best 100 alone, says so and asks for a narrower one. The year picker offers next year and the nine before it, plus
  every year of the listed subjects, since the server lists no years of the pool.
- `SubjectPanel` shows one subject: its name above the page, then on a wide page the years it ran in a main column,
  newest first -- the occurrences that year with their dates, status and place, and the posts about that year from every
  source with their roles, each linking to its post page -- beside a 22rem side column with its cadence, predicted next
  run, post counts, dates seen and other names. On a narrow page the facts come first, then the years. It names what
  failed to load and offers a retry.
- `SubscribersPanel` shows who receives posts: the subscribers -- the products that follow SCFD -- and their
  subscriptions, each naming the source and section it follows, or the tags, keywords or selector it follows when it has
  no section, with the date it began. A second line says when the subscriber last read and what waits for it (`read 3 hours
  ago · 1 event waiting, the oldest came 2 hours ago`); an archived subscription has none. An operator registers a subscriber and subscribes it by choosing a source and one of
  its sections; nothing here types a URL or a tag.
- Until the first read lands the lists say they are loading, never that they are empty. A subscription's `type` says what
  it follows: a section (`channel`), its `rules` (`tag`, `keyword`) or its named `selector`; one without a section is
  live, not a removed source. A section subscription may be narrowed by a filter key (`tag:music`), shown as
  `only tag music`. A section counts as removed only once the sections were read.

## Demo client

`createDemoScfdClient` (`src/integration/demo/`) is an isolated synthetic service for UI development; its transport
never reaches the network. `UseDemoConsole` checks the build mode literally in both uses, so a production build folds
them away and drops the demo client and its data.

- The demo refuses what the service refuses, in its words: a subscriber's slug, and the schedules
  `RegistrationRules.ValidateSchedules` turns down (`DemoScheduleRules`), such as an interval that carries a cron.
- `?fail=pipelines,runs` opens the demo with those reads answering 503, each named by the last word of its path
  (`tenants`, `overview`, `content-publishers`, `catalog`, `revisions`, ...); **Reset demo** ends it.
- olx.uz's Rentals show the rarer states: a capture schedule by calendar, a last run a restart interrupted, and a listing
  the `rental-terms@2` processor read. One subscription follows two tags instead of a section.
- Seed: twelve sources of seven publishers, as the iteration 1 mocks show them, all turned on; Afisha.uz and olx.uz's
  Rentals are collected by capture. A thirteenth, Kultura.uz, belongs to a catalog entry the instance turned off, so the Sources page leaves it
  out. Registered sources the instance never turned on: three publishers of events and two listing sites.
- `DemoContentSource.history` is the new posts on each of the 13 days before today, oldest first. `pastNewPosts` holds the
  new posts per UTC day the demo keeps no post for, by source -- each `history` and caex.uz's earlier weeks -- so the
  Overview's activity grid has a history.
- caex.uz's Calendar spans 22 earlier weeks, from 9 days back so its last week stays healthy: Post Preview Capture runs
  most days, processing on three days in four, new posts vary from none to dozens, two days have a failed discovery and
  two have new posts but no run. Its ids sit apart from the demo's sequence, so every later id stays put.
- Three sources run by stages, so every state the Overview reads shows somewhere. Anons.uz needs the operator: its host
  is paused after three refusals in a row, Concerts' discovery failed, its processing was cancelled and 12 found links
  wait for a Post FollowUp Capture; Exhibitions' discovery is overdue and its processing is running. uzexpocentre.uz
  failed once. caex.uz is healthy.
- A run started in the demo waits 2 seconds, works 0.9 seconds on each step of two items (2 seconds for a run without
  steps) and completes, whoever reads it; each step goes out on the demo's own run feed (`DemoRunFeed`), which is always
  connected, so the console shows it as it does the hub's.
- The run the demo keeps in progress never ends, so the Overview always has a running stage. A stage schedule's
  stored next time stands in for a scheduler that has not caught up; it comes due at that time, else rolled forward from
  its newest run by its interval.
- `DemoDetailsKinds` (`capture`, `postFollowUpCapture`) mirrors the service's
  `ContentSourceCollectionSelection.DetailsTypes`: only those runs cover a source's posts, so a source's last collection
  is the newest of them. Discovery pages through the listing without the details, and processing works on stored posts.
- `backlog` is the found links waiting for a details capture, per section, as the Post FollowUp Capture stage counts
  them: queued (`pending`) and `failed` apart; a section with no backlog has none waiting. The summary's backlog item
  counts the queued and the failed items together, as the service does.
- `isAttentionNeeded` mirrors `RunAttention.IsMatch`: failed, interrupted, or partial for a reason other than its page
  or item limit. A cancelled or interrupted run resolves itself, and the header shows a late schedule: neither is
  attention.
- `GET api/runs` answers the newest runs of each named pipeline, or of every pipeline, as the service does; an unknown
  pipeline is 404.
- `GET api/runs/{id}/steps` sums the demo run's own attempts by step, as the service sums a run's.
- Runs answer `GET api/content-sources/{id}/runs`: newest queued first, the id breaking a tie; filtered by pipeline,
  attention and a finished-time range `[from, to)` that drops the active runs; with the source's counts per pipeline over
  the whole history. The page token is base64url of the run's queue time and id, as the service's keyset tokens are.
- Summary answers `GET api/content-sources/{id}/summary` from the demo's own runs, schedules, backlog and host health, as
  the service does: each available section's three stages, what needs the operator, and the days with any run or new
  post.
- Catalog: turning on a `new` entry sets it up first -- one source per address, no sections and no schedules, as the
  service does. Neither switch changes a source's pipelines, so an `off` entry resumes as it was. A set-up source is filed
  under its site's publisher, declared on first use.
- The general query runs over synthetic rows: search over title and text, OR within a key and AND across keys, the
  three sorts, and facets that count the search and every selection but their own, zero counts kept; processed posts
  read their filter facts from the saved post.
- A pass's calls follow the inference log: the final call that produced the answer and, when `failedId` is set, a
  rate-limited call two minutes before it; a rule's answer has no calls.
- One demo post's tags pass failed and is parked after 12 tries; `demoRerunStatus` is what
  `GET api/processing/reruns/{runId}` answers over it. Neither the client nor the console reads a re-run yet.
- The media policy is held in memory as the real API holds it in settings: Media reads and saves it.
- The two footer review cases come first among the posts, keeping the existing demo posts' ids.

## Browser suite

`browser/*.browser.ts` runs over the demo as it is built (`vite.browser.config.ts`, the shipped build plus
`/harness.js`), because the dev server hides faults of the bundle and reloads every open page when a file changes. No
window opens: Chromium runs without one, and Playwright's WebKit keeps its own out of Mission Control since 1.63. The
package build must exist first (`pnpm build:packages`), as for `dev:demo`. From `apps/web`:

| When                                    | Command                                                           | Looks in                                |
| --------------------------------------- | ----------------------------------------------------------------- | --------------------------------------- |
| while building, one route or one test   | `pnpm test:browser:route posts`                                   | Chromium                                |
| every change                            | `pnpm test:browser`                                               | Chromium, 4 workers                     |
| before a merge                          | also `pnpm test:browser:webkit`                                   | WebKit, the engine of Safari, 2 workers |
| shared styles, many texts, a new fe sdk | also `pnpm test:sweep`                                            | Chromium: every page in every language  |
| before a release                        | both engines, then `pnpm iphone-check` and a look at its pictures | real Safari on an iPhone simulator      |

- One engine is enough for a change: WebKit takes about twice as long. It finds what Chromium does not, so nothing is
  merged without it.
- No more than two suites at once on one Mac, and no more workers than above: more made a run slower and brought
  timeouts. A second suite takes its own `BROWSER_SUITE_PORT`, which also names its folder,
  `node_modules/.playwright/{port}`. A timeout on a busy machine counts once it repeats alone.
- A tab opens with `openTab` and `test` of `OpenTab.ts`, which closes it after its test, also a failed one. Close a tab
  by hand only in a loop that opens many.
- A phone is its page in Safari, not its screen: `Phone` is 402 × 714 on a screen of 402 × 874, and `sizeOf(width)` gives
  the page of the other phone widths.
- `pnpm iphone-check` creates a simulator, opens five pages in its Safari, writes a picture of each to
  `node_modules/.playwright/iphone` and deletes the simulator. A device name after it takes another phone. Playwright's
  WebKit has neither Safari's bars nor its overlay scrollbars, and no script turns the phone or types on it: those take a
  phone in the hand.

`KeyRoutes.browser.ts` opens every key route at the sizes of `widths-automated.md`, a phone's less Safari's bars; its
assertions are generic only. `LiveRuns.browser.ts` shows a started run move on by itself while a quiet console asks
nothing. `LazyViews.browser.ts` opens a tab whose code came while the page was idle, and one whose code did not load.

A component test asserts what an operator sees or does -- a role, a name, words, a state -- never a class. What only a
browser can measure is measured here: `ConsoleLayout.browser.ts` (the source page's header, filter bar and cards, the
reach on Runs and Posts), `ConsoleLooks.browser.ts` (focus rings, reach, card padding, columns and trims across the
console; `Harness.ts` draws a part in a state the demo never shows) and `SourceSticky.browser.ts` (what stays while
the source page scrolls). `ConsoleControls.browser.ts` drives the carousel, the picker, the calendar and the search by
mouse, keys and finger, and checks that every control has a name. `Subjects.browser.ts` scrolls the Subjects list to its
end. SDK components are tested in the SDK.

`Pages.browser.ts` opens a page of every route at 320, 768 and 1440 px, one test a page, and fails one with a problem
that `problemsOf` (`PageProblems.ts`) finds, or that logs an error:

- the page scrolls sideways, a box runs past its column, or a control stands off the screen where no scroll brings it;
- words or controls are cut without dots, a word breaks in the middle, words run out of their pill or card, lie over
  other words, or lie under or right against another box;
- a control has no name, takes part of another's central 24px square, or misses its 44px reach under touch.

A new route adds its path to `ConsolePages.ts`. A wrapped row of links or chips closer than 44px sets
`--coarse-hit-gap` to its own gap, so no touch hit area covers a neighbour. A list that has no room for 44px each
declares itself `dense` (`data-touch-change`), and its controls keep 24px.

`pnpm test:sweep` (`Sweep.browser.ts`, its own `playwright.sweep.config.ts`, Chromium alone) looks for the same problems
over the whole matrix: every page, and the views and layers a press opens (`Views`: rows, calendar, filter panels, menus,
dialogs, pickers, the More sheet, a search with no match), in English, Russian and Uzbek at 320, 375, 425, 767, 768,
1023, 1024 and 1440 px. One load serves a language on a device class, which is then resized. In English, at 375 and
1440 px, it also measures every shown text (4.5:1, large 3:1) and every icon that stands alone in a control (3:1), in light
and in dark (`faintInks`). It takes some minutes, so it is no part of the normal run: run it after a change to a shared
style or component, to many texts, or to the fe sdk's version. `Exceptions` in the file names each problem it lets
through, and why; a finding that is not there fails the sweep and leaves a screenshot in
`node_modules/.playwright/{port}/results`. A new page is swept by itself; a new layer adds its opener to `Views`.

The rest of this section is about `KeyRoutes.browser.ts`.

- Three runs share each page size: `mouse` (no touch); `touch` (`hasTouch` and `isMobile`, what a phone, a tablet or
  DevTools device mode reports); `touch rules` (a mouse, with every input media query answered as touch, so our own
  touch rules apply while the browser behaves as for a mouse).
- `touch` against `touch rules` isolates the browser: it must change nothing. `mouse` against `touch rules` isolates our
  rules: every element whose own styles change (an origin) must be declared in `TouchDeclarations.ts`; boxes that only
  move are its consequences. Together they cover every difference between `mouse` and `touch`.
- Each route runs as three tests, one per size group, in parallel (`widths-automated.md` § On every layout change:
  parallel batches); the groups are the table's phones and tablet in both orientations, each breakpoint edge, 1440, 2560
  and the short landscape phone. Titles start with the route, so `-g posts` selects its groups. Within a size the three
  runs load together and every assertion reads that one load.
- Each size starts from a fresh load, as a person opening the page on that device would: a mobile WebKit page resized in
  place keeps its old visual viewport. `settle` waits until the layout holds still -- two equal signatures 120ms apart,
  with no animation or transition running, every view's code here and every image settled but a lazy one below the
  screen -- and fails a page that never does.
- The probes in `Probe.ts` run inside the page: each is self-contained, as Playwright sends its source, so none may use
  anything outside its own body.
- `neutralScrollbarsScript` draws no scrollbar in any run. Thickness follows the OS setting (classic or overlay), not the
  input: desktop WebKit reserves 10px where touch WebKit reserves none, and a flex line that once held a classic bar kept
  its 10px in one run only. With no bar anywhere, a box differs only by our rules or by the browser's input behaviour. A
  constructed sheet applies before the first layout, so no run lays out twice. Sideways overflow is still read from
  `scrollWidth`, which no scrollbar style changes.
- After a media rewrite the probe lays `main` out from scratch: WebKit keeps the scrollable overflow it computed under the
  old media (`main` went on scrolling sideways, 498 > 365 at 375 on Runs), though a fresh layout of the same styles does
  not. Only `main`: a whole-page relayout also dropped the sideways filter row's 10px scrollbar, which the `touch` run
  (real touch media) keeps, and moved 958 boxes on /sources. No device rewrites its media after load.
- `shootPage` keys a body child by what it is, not where it sits: portal layers (the `z-modal` layer, live regions) are
  added to the body when first used, so their order differs between runs; below the body the index is stable.
- A box clipped to 1px or less draws nothing (sr-only text, live regions), nor does anything inside it, so its styles are
  not compared; WebKit left the live regions' inherited color stale in one run only. An element clipped in one run and
  drawn in the other still differs: it is only in one shot.
- Three resolved values follow the layout rather than a rule, so they are not origins: an `auto` margin's length,
  `position: relative` with no offset (it moves nothing, only anchors a hit area) and `overflow` around content that does
  not overflow (it clips nothing). A text style the element inherits, changed exactly as its parent's, is the parent's
  change -- only the parent is an origin (a field's 16px text reaches its value and icon spans). A scrollbar that appears
  because content grew is a consequence, not an origin. The innermost boxes that changed size are reported, so a failure
  names where the move starts.
- The reach audit hit-tests every visible control under touch: 81 points over the 44px square centred on it (its box
  where larger). A control passes when every point lands on it, or, in a dense row, on a neighbouring control while the
  central 24px square stays its own (WCAG 2.5.8 spacing); points that land on nothing are the miss. A control that
  misses at the page's resting scroll is scrolled to the middle of its scrollers and tested again, as a person scrolls
  before tapping: at rest the frame's bars (top bar, bottom bar) may cover part of a control below the fold. Every
  scroller is put back afterwards, so the next load starts from the same place in every run.
- `scope`, a selector, limits the audit to the controls inside an open layer, such as a drawer above an inert page. An
  edge of a region that scrolls on past it (the page's scroll region above a bottom bar) is not measured against what
  lies past it: a scroll brings the control into the open. A control another layer covers at its centre (a sticky head
  over a scrolled row) is out of reach anyway.
- `TouchDeclarations.ts` lists the touch changes our components declare in their docs; each element carries
  `data-touch-change` with the kind, so the code, the doc and the list name the same thing. A reach allowance marks a
  dense list: its controls need only the central 24px square of their own, never less. A reach miss also names the box
  that scrolls sideways around it (`scroller`). The class only the SDK's `SidebarMenuItem` and `SidebarMenuGroup` rows
  carry is their drawer touch height. The size where the shell itself differs by input is declared in `responsive.md`
  § Screen classes -- a screen under 500px high with a coarse pointer is a phone, with a fine one it is not -- and
  compares nothing between inputs.
- The drawer step opens at a phone under 768px wide, where the bottom bar's More tab holds the full sidebar. Its rows
  are 44px tall in a drawer (`SidebarMenu.spec.md` § Touch: "row and group toggle in a drawer: 36px → 44px tall"); the
  generic checks run inside it: nothing scrolls sideways and every control keeps its 44px reach.

## Commands

Run from the frontend root; `dev`, `typecheck` and `test` build `fe-scfd` first, since `apps/web` reads its `dist/`.

```sh
pnpm install --frozen-lockfile
pnpm dev            # https on 8398, /api proxied to VITE_API_TARGET (the source host's https profile is 8400)
pnpm lint && pnpm test && pnpm build && pnpm check:package
```

`pnpm dev:http` or `VITE_HTTPS=false pnpm dev` skips local certificate setup; `VITE_API_TARGET` picks another backend.

## Delivery

`pnpm build` builds `fe-scfd` and the standalone app in `apps/web/dist/`. `publish-packages.yml` (paused, manual dispatch only) would publish
`fe-scfd` at the version its `fe-v*` tags and npm give.

- `UseSystemStatus` follows the backend's status for the component's lifetime: read on mount, every five minutes while
  the tab is visible, and at once when it returns. Its version is the release the host serves now, which the frame's
  version badge compares with the one this tab loaded.
- `vite.config.ts` provides `virtual:scfd-theme.css`: the custom properties of the console's one theme
  (`.theme-platform`, light and dark), generated by the fe sdk's theme engine in place of the sdk's `themes.css` with
  every theme.
- It serves and emits `/theme.js`: the fe sdk's pre-paint colour script for the console's storage key, so a dark console
  never flashes light. A same-origin file rather than an inline script, so a strict Content-Security-Policy needs no
  hash for it.
