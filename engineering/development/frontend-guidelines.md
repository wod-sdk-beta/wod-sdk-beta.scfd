# wow-two-sdk-beta.scfd — Frontend Development Guidelines

Defer to `wow-two-ws/conventions/development/frontend/`.

## Workspace

- Frontend root: `engineering/codebase/scfd.frontend-services/`; Node `24.11.0` from `.nvmrc`, `pnpm@10.33.2`.
- `packages/fe-scfd` is `@wow-two-beta/fe-scfd`, published to npm: `./contracts` (the TypeScript mirror of the
  registry contract), `./kit` (`createRegistryClient`) and `./admin` (the console's provider and page panels). It peers `@wow-two-beta/fe` at `>=0.0.n <0.1.0`, `n` the pinned
  version; `check:package` enforces it and fails when one of the three exports is missing.
- `apps/web` is `@scfd/web`, private: the console, one route per page (Home; Sources and a source with its
  Overview, Posts, Processed, Pipelines, Runs and Settings tabs; Pipelines; Subjects and one subject; Subscribers;
  Access) inside the fe sdk `AppFrame`. Posts shows the original post. The post page (`/sources/{id}/posts/{postId}`)
  sets the photos and a listing's fact panels (property, building and finish, one per feature group) in a main column
  beside a 22rem side column (offer, place, capture, revisions); its header links the processed post when one exists,
  and processing answers live only there. Processed uses the same media proportions and
  shows the model's fields and AI brand mark. Event dates and stated event languages sit in the extraction summary. The AI brand mark
  (`@wow-two-beta/fe/domain/aiBrands`) has a tooltip with the model, cost,
  latency, tokens and prompt version.
  The processed post page (`/sources/{id}/processed/{postId}`) puts the original title and the post's dates above the
  page, as the post page does, then centers the full photo and shows tags, extraction evidence and AI passes; the tags
  and links sit in a side column. The Posts and Processed tab labels carry the source's totals
  (`Posts 88`) and a pill first in the filter row reads the match count (`12 of 88`) only while a search or filter
  narrows; hosted pages join as consumers forward to them. On screen it says source, group, section, collection and
  subscriber, never host lane, tenant or scope names; a stage's pipeline goes by its initials (`PPC`,
  `PFC`, `PCP`) in compact places and by its full name in headings and sentences (`product/glossary.md` § Stages). It
  takes `fe-scfd` by `workspace:*`, through its `exports` only — the way a product would; the package never imports
  `apps/`.
- The console counts a run as needing attention -- Home's failed count, Runs' "Needs attention" chip -- when it
  failed, was interrupted, or ended `partial` for a reason other than `pageLimit` or `itemLimit`; a run that stops
  at its own limit is a normal stop (`ConsoleFormat.isFailedRun`).
- The Overview's activity grid (`SourceActivityCells`) draws the summary's 371 UTC days: danger with a cross on a failed run,
  else success; fill 0 empty, 1 runs without new posts, 2-4 by new-post terciles; new posts but no run is success 1 (a
  toneless day draws empty). A day opens Runs at `?day=YYYY-MM-DD`, its UTC `[from, to)` alongside the chips.
- App source uses `bootstrap`, `presentation`, `application`, `domain`, and `integration` layers.
- Routes live in `src/bootstrap/router/Routes.ts` on the fe sdk router (`createAppRouter`, `lazyPage`); a new hosted
  page is one route there, its path a constant in `fe-scfd/contracts`, its props decoded from the route.
- The kit is form-agnostic: it calls the consumer's origin (Form 1) or the service's (`baseUrl`), never both, with the
  SCFD API key in `X-Api-Key` when one is given.
- Management screens live in `fe-scfd/src/admin/`, exported as `./admin`, each taking an optional client; the console page composes them, and a central console or a product's admin page imports the same export.
  The console never builds a management screen of its own.

## Screens

- The console serves three classes: phone, tablet and desktop. Desktop is primary; phone and tablet adapt it.
- `AppRoot` declares them once with `provideDeviceTargets([Phone, Tablet, Desktop], TailwindBreakpoints)` from
  `@wow-two-beta/fe/foundation/device`; the console keeps Tailwind's default breakpoints. `AppFrame` follows the
  provided class by itself, so a landscape phone (844 × 390, finger) gets the phone layout with its bottom bar.
- A script reads the class only through `useDeviceClass()`; never `window.innerWidth` or an ad hoc media query.
- CSS follows the class through the SDK variants `phone:`, `tablet:`, `desktop:` and their `not-*` wherever the
  decision is which layout the shell serves: the trail's breadcrumb against the phone title, the bar's controls
  against the same controls above the page, the group pill the phone has in place of the breadcrumb. They are written as
  overrides of an unattributed base, for the class is set after mount. `sm:`..`2xl:` and container queries stay for
  width-only decisions: column counts, truncation, spacing, a column dropped for room. A test that needs the class
  mounts under the console root (`apps/web/tests/DeviceClass.test.ts`).
- Verify the three classes at the sets in `wow-two-ws/conventions/development/frontend/shapes/app/responsive/widths-manual.md`
  (by hand) and `.../widths-automated.md` (by tests), phone and tablet in both orientations. Wiring:
  `.../responsive/device-class.md`.

## Post card galleries

- Every post card gallery (Posts, Processed) fills auto columns at `postGalleryMinColumnWidth` from
  `PostGalleryStyles.ts`, so the sidebar open or collapsed to its rail changes the count (four to five at 1440).
  Review tablet and phone column counts separately.
- Over cover images, use the Ocharo Events glass badge treatment. `InertPill` with `InertPillVariant.Tint`
  uses the SDK tint surface, a dark translucent wash, and white icon and text; `Frost` sits on an already blurred panel. Keep labels short and provide a meaningful
  accessible name for each icon-only pill.
- Listing cards lead with an offer pill and share one layout for price, rooms, area, floor and location. Keep
  the original title available as the card link's accessible name and on the detail page. Flag conflicting
  floor values for review and keep the captured values in the detailed record.
- Use distinct icon and time pills for the external publication and first collection. Add the stated move-in day
  when it is known for an apartment rental. Keep the publication, collection and availability dates independent.

## Trail and group names

- The console trail on a tablet or desktop reads `Sources › [group glyph] group › [type glyph] source`. The source
  crumb always carries a title, never its glyph alone and never the host name. It is the type glyph and the type label
  (`sourceTypeLabel`: "Website", "Instagram", ...) when the source is the only one of its read method in its group, and
  the glyph and the source's name when the group holds two or more of that type, so they can be told apart. A source
  with no group, or one whose group is unknown, keeps the glyph and its name. The crumb's hover `title` is always the
  source's name. The phone bar's one title stays the source's name, never the type label.
- Compact places print `groupLabel(group)`, the group's short name or else its name: the trail's group crumb, the
  sidebar tree, the group tile and section heading on Sources. Where it shortens, the full name is the `title` or
  tooltip. Search matches both names. Places that identify the group authoritatively keep the full name: the accessible
  names of a group's tile and list, the Groups dialog, the Settings group picker and the group link's tooltip.
- Every source has a group: each registry declares one, even for a lone source. The console's `Other` bucket and the
  trail's no-group case are only a safety net for a source filed under none.

## Commands

Run from the frontend root; `dev`, `typecheck` and `test` build `fe-scfd` first, since `apps/web` reads its `dist/`.

```sh
pnpm install --frozen-lockfile
pnpm dev            # https on 8398, /api proxied to VITE_API_TARGET (the source host's https profile is 8400)
pnpm lint && pnpm test && pnpm build && pnpm check:package
```

`pnpm dev:http` or `VITE_HTTPS=false pnpm dev` skips local certificate setup; `VITE_API_TARGET` picks another backend.

## Delivery

`pnpm build` builds `fe-scfd` and the standalone app in `apps/web/dist/`. `publish-packages.yml` publishes
`fe-scfd` at the version its `fe-v*` tags and npm give.
