# CalendarHeatmap

The fe sdk's `HeatmapCalendarGrid` with a card per day. Built here first, generic, to move into the SDK grid once the
developer approves how it looks; then this file and the component go, and callers import the SDK grid again. Its place
among the staged pieces: [presentation.md](../../presentation.md).

Source: [CalendarHeatmap.vue](CalendarHeatmap.vue). Copied from `HeatmapCalendarGrid` at `fe-v0.0.77`
(`src/presentation/display/heatmapCalendarGrid/`). Everything that spec states holds
here unless a section below changes it: the layout, the cells and fills, today and the chosen ring, the roving tab
stop, the keys, the tooltip's placement and flipping, touch hit areas and accessibility.

## What it adds

| Area                             | SDK grid at `fe-v0.0.77`                                         | CalendarHeatmap                                                                          |
| -------------------------------- | ---------------------------------------------------------------- | ---------------------------------------------------------------------------------------- |
| Cells                            | `HeatmapCalendarGridCell`                                        | generic: `TCell extends HeatmapCalendarGridCell`, so a cell carries the card's data      |
| Tooltip                          | the one-line `label`                                             | the `tooltip` slot inside a card surface; the `label` when the slot is absent            |
| Mouse, pen, keyboard             | hover or focus shows the label; a click or Enter toggles the day | the same, with the card                                                                  |
| A finger's tap, with the slot    | —                                                                | shows the card held open and emits nothing; the card takes presses for its buttons       |
| A finger's tap, without the slot | toggles the day and shows the label                              | the same                                                                                 |
| Hiding                           | pointer leave, blur, Escape, a press outside the grid            | the same; a held card ignores leave and blur and stays open while presses land inside it |

The tap is read from the press's `pointerType` (`touch`), not from a media query, so a touch laptop's mouse still
chooses by click.

## Slots

| Slot      | Props                    | Meaning                                                                                                                                                                |
| --------- | ------------------------ | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `tooltip` | `{ day, cell, isTouch }` | The card's content. `day` is the `Temporal.PlainDate`; `cell` the caller's cell, none for a range day left out; `isTouch` is true when a finger's tap opened the card. |

- The grid draws the card's surface (`bg-popover`, border, radius, shadow) and places it as the SDK tooltip: above the
  day, flipped below without room, shifted inside the viewport, following scrolling.
- Shown by a mouse or the keyboard, the card is `role="tooltip"` and passes presses through. Held open by a tap, it is
  `role="dialog"` named by the day's label and takes presses, so a button inside it acts; the grid never chooses the
  day for it. A caller that needs the click's action on touch puts it on a button shown when `isTouch` is true.
- The card stays open until a press outside the grid and the card, a tap on another day (which shows that day's
  card), or Escape.
- `data-calendar-card` reads `pointer` or `touch`.

## Everything else

Props, the `select` emit, the `{ el }` handle, the `HeatmapCalendarGrid.label` message key and the non-goals are the
SDK grid's. The fills, tones, marks and levels are imported from `@wod-sdk-beta/fe/presentation/display`, so the
caller's key and this grid read the same table.

## Extraction

- Move the slot, the generic cell and the held card into `HeatmapCalendarGrid`, and this table's rows into its spec's
  Interaction, Touch and Slots sections.
- Drop the local `precedes` and `localToday` helpers: the SDK has the Temporal runtime this package does not depend on.

## Verification

- [CalendarHeatmap.test.ts](../../../../../tests/CalendarHeatmap.test.ts): the card's slot props, the label fallback, a
  click against a tap, the held card's buttons, hiding, and the scroll to the newest week.
- [ConsoleControls.browser.ts](../../../../../../../apps/web/browser/ConsoleControls.browser.ts), in Chromium and
  WebKit: the card on hover, the arrow keys and Escape, a tap that holds the card open, its button, and a tap outside.
- Not yet verified: the card's placement at the viewport edge, and a real finger on a device.
