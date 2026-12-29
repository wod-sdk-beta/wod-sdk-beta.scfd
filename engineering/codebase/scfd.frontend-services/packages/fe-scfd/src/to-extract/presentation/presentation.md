# To extract: presentation

Components and styles staged for `presentation/` of the shared frontend SDK, `@wod-sdk-beta/fe`, in the folders they land
in. The rules of the staging folder hold here: only its own files and the package's peers are imported, no product word,
no export from the package.

| File here                                         | Holds                                                                                                                               | Target in the SDK                                                                       |
| ------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------- |
| `display/calendarHeatmap/CalendarHeatmap.vue`     | the calendar grid with a card per day, and a tap that holds the card open ([spec](display/calendarHeatmap/CalendarHeatmap.spec.md)) | folds into `display/heatmapCalendarGrid`: a `tooltip` slot, a generic cell, a held card |
| `display/overMedia/OverMediaStyles.ts`            | `OverMediaStyle`: a control, a missing control, a mark and the text fade over a photo; `MediaCardReveal`                            | `display/mediaCard`                                                                     |
| `display/overMedia/OverMediaStyles.ts`            | `UnpicturedCardFade`: a stronger fade while a card shows no photo                                                                   | `display/mediaCard`: see below                                                          |
| `display/overMedia/MediaCardCarouselControls.vue` | a carousel's arrows in a `MediaCard`, shown while the card is hovered or holds focus, always without hover                          | `display/carousel`: a `CarouselControls` member that follows the card                   |
| `display/flowCanvas/`                             | a flow of nodes in lanes on a plane that pans and zooms ([spec](display/flowCanvas/FlowCanvas.spec.md))                             | `display/flowCanvas`, over `layout/canvasArea`                                          |
| `feedback/orientationGate/`                       | holds a screen back on a phone held the wrong way ([spec](feedback/orientationGate/OrientationGate.spec.md))                        | `feedback/orientationGate`                                                              |
| `layout/scrollArea/UseScrollEdges.ts`             | `useScrollEdges`: which side of a sideways scroller has more; `scrollEdgeMask`, the fade over that side                             | `layout/scrollArea`                                                                     |
| `overlays/tooltipLines/`                          | `TooltipLines`, one fact per line in its tone; `tooltipLinesText`, the same as plain text                                           | `overlays/tooltip`                                                                      |
| `forms/choicePicker/ChoicePicker.vue`             | a named picker built from an options list; its placeholder shows while the value matches no option                                  | `forms/selectPicker`                                                                    |

## What the SDK has already

Read in the pinned 0.0.97 and in 0.0.119, the newest source; both have the same members unless a row says otherwise.

| SDK                                                                | Here                                                                                                                                              |
| ------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------- |
| `CarouselNavVariant.Glass`                                         | used for the arrows' look                                                                                                                         |
| `CarouselControls.Hover`                                           | not usable in a `MediaCard`: it follows the carousel's own hover, and the card's stretched link and text panel lie over the carousel              |
| `MediaCard`'s built-in fade                                        | the same fade, private to `MediaCard`; `OverMediaStyle.Fade` gives it to any text panel over a photo, and `MediaCard` can share it after the move |
| `HeatmapCalendarGrid`                                              | one-line label only; no slot, and a tap chooses the day at once                                                                                   |
| `SelectPicker`, `SelectPickerContent`, `SelectPickerItem`          | `ChoicePicker` composes them; the SDK has no single tag that takes the options                                                                    |
| `Tooltip`                                                          | takes `content` or a slot; no toned lines                                                                                                         |
| `InertPill`, `SearchInputShape.Pill`, `FocusRing`, `CoarseHitArea` | used as they are; nothing staged                                                                                                                  |

## On the move

- `MediaCard`'s fade runs out where its text begins: over the fallback tile of a light theme the title's top line has a
  contrast of 1.9-2.6:1, and 4.5 is needed. The card should draw `via-shade-65 to-shade-50` without `media`, and through
  a prop while its photo is not drawn or failed, which only the caller knows; its mask already feathers the top 2rem.
  Then `UnpicturedCardFade`, which reaches the private fade by selector, goes with its `data-pictured`.
- `useScrollEdges` serves Remi's `BoardPage` by its getter of the scroller and its `right` alone; the sides are physical,
  so a right-to-left page needs a look first.
- `OverMediaStyle` writes `white/20` and `black/35`; the SDK's `frost-20` and `shade-35` are the same colours, rounded
  differently by at most one step of 255.
- `ChoicePicker` keeps the value it is given: it emits only a choice, never an empty value.
- `SelectPickerTrigger`'s arrow is announced as an unnamed image: the SDK's icon there lacks `aria-hidden`.
