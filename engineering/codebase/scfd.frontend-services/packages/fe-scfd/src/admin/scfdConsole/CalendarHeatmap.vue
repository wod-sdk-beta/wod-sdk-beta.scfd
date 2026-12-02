<script lang="ts">
import {
  HeatmapCalendarGridFills,
  type HeatmapCalendarGridCell,
  HeatmapCalendarGridMark,
  type HeatmapCalendarGridTone,
} from '@wow-two-beta/fe/presentation/display';
import { AriaAttribute, Key } from '@wow-two-beta/fe/foundation/dom';
import { DaysPerWeek, MonthsPerYear, TimeFieldWidth } from './TimeUnits';
import { Placement } from '@wow-two-beta/fe/presentation/overlays';

/** The lowest activity level drawn in the strong colour. @internal */
const StrongLevel = 3;

/** The fewest week columns a month label needs to be drawn (columns). @internal */
const MinMonthMarkerColumns = 3;

/** Every this many weekday rows carries its label (rows). @internal */
const LabelStride = 2;

/** The digits of a year in a padded date part. @internal */
const YearDigits = 4;

/*
 * SDK extraction candidate: extends the fe sdk's `HeatmapCalendarGrid` (`@wow-two-beta/fe/presentation/display`),
 * copied from `fe-v0.0.77`, with a `tooltip` slot that renders each day as a card, and a finger's tap that shows the
 * card, held open for its buttons, instead of choosing the day. Generic: no product term inside. Once it looks right
 * it moves into the SDK grid, and this file goes. The contract and the delta: `CalendarHeatmap.spec.md`.
 */

/** @internal The SDK grid's day, `Temporal.PlainDate`. */
type PlainDate = HeatmapCalendarGridCell['date'];

/**
 * A calendar day, the SDK grid's `Temporal.PlainDate`. An interface rather than an alias, so the published
 * declarations name it here: this package has no `temporal-polyfill` dependency to name the Temporal type through.
 */
// eslint-disable-next-line @typescript-eslint/no-empty-object-type -- a named stand-in for the SDK's day, see above
export interface CalendarHeatmapDate extends PlainDate {}

/** Defines props for the per-day activity calendar; a cell may carry more fields for the `tooltip` slot. */
export interface CalendarHeatmapProps<TCell extends HeatmapCalendarGridCell = HeatmapCalendarGridCell> {
  /** The days that carry activity; a range day without one draws empty, named by its date. */
  readonly cells: ReadonlyArray<TCell>;
  /** The first day drawn. Defaults to the day after the same date a year before `to`. */
  readonly from?: CalendarHeatmapDate;
  /** The last day drawn. Defaults to `today`. */
  readonly to?: CalendarHeatmapDate;
  /** The day that wears the today ring. Defaults to the current ISO date in the runtime's time zone. */
  readonly today?: CalendarHeatmapDate;
  /** The chosen day, controlled; `null` chooses none. Omitted, the grid keeps its own choice. */
  readonly selected?: CalendarHeatmapDate | null;
  /** The live state: today's ring pulses, and holds still under reduced motion. */
  readonly isLive?: boolean;
  /** The first weekday of a column — `0` Sunday, `1` Monday. Default `1`. */
  readonly weekStart?: 0 | 1;
  /** The 12 month labels, January first. Defaults to the locale's short month names. */
  readonly monthLabels?: ReadonlyArray<string>;
  /** The 7 weekday labels, Sunday first. Defaults to the locale's short weekday names. */
  readonly weekdayLabels?: ReadonlyArray<string>;
}

/** The `tooltip` slot's props: the day the card describes, its cell, and whether a finger opened it. */
export interface CalendarHeatmapTooltipProps<TCell extends HeatmapCalendarGridCell = HeatmapCalendarGridCell> {
  /** The day. */
  readonly day: CalendarHeatmapDate;
  /** The caller's cell for the day; none for a range day the caller left out. */
  readonly cell: TCell | undefined;
  /** A finger's tap opened the card: it stays open for its buttons, and the tap chose nothing. */
  readonly isTouch: boolean;
}

/** @internal The fill of a day with no tone or no level. */
const EmptyFill = 'bg-muted';

/** @internal The mark colour on a faint fill, in either theme. */
const FaintMark = 'text-foreground/65';

/** @internal The mark colour per tone on a strong fill (levels 3-4) and on the middle fill (level 2). */
const MarkColours: Readonly<Record<HeatmapCalendarGridTone, readonly [string, string]>> = {
  success: ['text-success-foreground/90', 'text-foreground/65 dark:text-success-foreground/90'],
  warning: ['text-warning-foreground/90', 'text-foreground/65 dark:text-warning-foreground/90'],
  danger: ['text-destructive-foreground/90', 'text-foreground/65 dark:text-destructive-foreground/90'],
};

/** @internal The days an arrow key moves the focus, left to right: a week per column, a day per row. */
const ArrowSteps: Readonly<Record<string, number>> = {
  [Key.ArrowLeft]: -DaysPerWeek,
  [Key.ArrowRight]: DaysPerWeek,
  [Key.ArrowUp]: -1,
  [Key.ArrowDown]: 1,
};

/** @internal The pointer type of a finger. */
const TouchPointer = 'touch';

/** @internal One drawn day. */
interface GridDay {
  readonly key: string;
  readonly date: CalendarHeatmapDate;
  readonly column: number;
  readonly row: number;
  readonly label: string;
  readonly fill: string;
  readonly split: string | undefined;
  readonly mark: HeatmapCalendarGridMark | undefined;
  readonly markColour: string;
}

/** @internal A month label and the columns it spans. */
interface MonthMarker {
  readonly key: string;
  readonly month: number;
  readonly column: number;
  readonly span: number;
}

/** @internal Whether day `a` comes before day `b`, without the Temporal runtime this package does not depend on. */
function precedes(a: CalendarHeatmapDate, b: CalendarHeatmapDate): boolean {
  return a.until(b).sign > 0;
}

/** @internal Resolves a mark colour readable on its fill in either theme. */
function markColour(tone: HeatmapCalendarGridTone | undefined, level: number): string {
  if (!tone || level <= 1) return FaintMark;
  const [strong, middle] = MarkColours[tone];
  return level >= StrongLevel ? strong : middle;
}
</script>

<script setup lang="ts" generic="TCell extends HeatmapCalendarGridCell">
import { computed, nextTick, onMounted, shallowRef, useAttrs, useTemplateRef, watch } from 'vue';
import { TemporalCodecs } from '@wow-two-beta/fe/foundation/datetime';
import { useLocale, useLocaleFormatters } from '@wow-two-beta/fe/foundation/i18n';
import { AnchoredPositioner, Direction, Portal, useDirection } from '@wow-two-beta/fe/foundation/primitives';
import { useEscape } from '@wow-two-beta/fe/foundation/shortcuts';
import { useControlled } from '@wow-two-beta/fe/foundation/state';
import { CoarseHitArea, cn } from '@wow-two-beta/fe/foundation/styles';

/**
 * Renders per-day activity as week columns over weekday rows, month labels above, one button per day.
 * Every day's tone, level, mark, split and label come from `cells`; the grid holds no rule of its own.
 * A `tooltip` slot turns the one-line label into a card: a mouse or the keyboard shows it while it hovers or focuses
 * a day and a click chooses the day; a finger's tap shows it held open and chooses nothing, so the card's own buttons
 * act. Without the slot the label shows, and a tap chooses the day, as in the SDK grid.
 */
defineOptions({ name: 'CalendarHeatmap', inheritAttrs: false });

const props = withDefaults(defineProps<CalendarHeatmapProps<TCell>>(), {
  /* `cells` stays declared-required, so Vue still warns when it is missing, but an absent value draws the empty
     range rather than throwing in the walk below. */
  cells: () => [],
  from: undefined,
  to: undefined,
  today: undefined,
  selected: undefined,
  isLive: false,
  weekStart: 1,
  monthLabels: undefined,
  weekdayLabels: undefined,
});

const emit = defineEmits<{
  /** Fires when the reader toggles a day: that day, or `null` when it was already the chosen one. */
  select: [date: CalendarHeatmapDate | null];
}>();

const slots = defineSlots<{
  /** The card a day shows in place of its label; the grid draws the card's surface around it. */
  tooltip?(props: CalendarHeatmapTooltipProps<TCell>): unknown;
}>();

/** The day the shared tooltip describes, the cell it points at, and whether a finger's tap holds it open. */
interface Hint {
  readonly key: string;
  readonly date: CalendarHeatmapDate;
  readonly label: string;
  readonly cell: TCell | undefined;
  readonly anchor: HTMLElement;
  readonly isPinned: boolean;
}

const attrs = useAttrs();
const locale = useLocale();
const formatters = useLocaleFormatters();
const direction = useDirection();
const el = useTemplateRef<HTMLDivElement>('el');
const scroller = useTemplateRef<HTMLDivElement>('scroller');
const card = useTemplateRef<HTMLDivElement>('card');

const { value: selected, setValue: setSelected } = useControlled<CalendarHeatmapDate | null>({
  controlled: () => props.selected,
  default: null,
  onChange: (next) => emit('select', next),
});

/** The day that holds the tab stop once the reader moved it. */
const activeKey = shallowRef<string | null>(null);

/** The shared tooltip, while a day shows it. */
const hint = shallowRef<Hint | null>(null);

/** The pointer type of the last press on a day, so a tap can show the day's card. */
let pressedPointer = '';

/** The day that wears the today ring. */
const todayDate = computed(() => props.today ?? localToday());

/** The drawn range, first day to last, in order whichever way round the props came. */
const range = computed(() => {
  const last = props.to ?? todayDate.value;
  const first = props.from ?? last.subtract({ years: 1 }).add({ days: 1 });
  return precedes(last, first) ? { first: last, last: first } : { first, last };
});

/** The caller's cells by ISO date; a later cell for the same day wins. */
const cellByDay = computed(() => {
  const map = new Map<string, TCell>();
  for (const cell of props.cells) map.set(cell.date.toString(), cell);
  return map;
});

/** The days, the week count and the month labels; a label too close to the next one gives way to it. */
const layout = computed(() => {
  const { first, last } = range.value;
  const lookup = cellByDay.value;
  // Temporal `dayOfWeek` runs Monday 1 to Sunday 7; `% 7` makes it Sunday 0.
  const offset = ((first.dayOfWeek % 7) - props.weekStart + 7) % 7;
  const count = first.until(last).days + 1;
  const days: Array<GridDay> = [];
  const markers: Array<{ month: number; column: number }> = [];
  let index = offset;
  for (let date = first; days.length < count; date = date.add({ days: 1 })) {
    const column = Math.floor(index / 7);
    const isMonthStart = date.day === 1 || days.length === 0;
    if (isMonthStart && !markers.some((marker) => marker.column === column))
      markers.push({ month: date.month, column });
    days.push(drawDay(date, column, index % 7, lookup.get(date.toString())));
    index += 1;
  }
  const weeks = Math.floor((index - 1) / 7) + 1;
  const months: Array<MonthMarker> = markers
    .filter((marker, at) => (markers[at + 1]?.column ?? Infinity) - marker.column >= MinMonthMarkerColumns)
    .map((marker) => ({
      ...marker,
      key: `${marker.month}-${marker.column}`,
      span: Math.max(1, Math.min(3, weeks - marker.column)),
    }));
  return { days, weeks, months };
});

/** The 12 month labels, January first. */
const monthNames = computed(
  () =>
    props.monthLabels ??
    Array.from({ length: MonthsPerYear }, (_unused, at) => formatters.value.monthName(at + 1, 'short')),
);

/** The weekday labels, top row first; every other row stays blank to avoid clutter. */
const weekdayRows = computed(() =>
  Array.from({ length: 7 }, (_unused, row) => {
    const day = (row + props.weekStart) % 7;
    const label = props.weekdayLabels?.[day] ?? formatters.value.weekdayName(day === 0 ? 7 : day, 'short');
    return { day, row, label: row % LabelStride === 0 ? label : '' };
  }),
);

/** The chosen day as an ISO date. */
const selectedKey = computed(() => selected.value?.toString() ?? null);

/** Today as an ISO date. */
const todayKey = computed(() => todayDate.value.toString());

/** The day that holds the tab stop: the moved-to day, else the chosen day, else today, else the last day. */
const tabStopKey = computed(() => {
  const first = range.value.first.toString();
  const last = range.value.last.toString();
  const isWithin = (key: string | null): key is string => key !== null && key >= first && key <= last;
  const wanted = activeKey.value ?? selectedKey.value ?? (isWithin(todayKey.value) ? todayKey.value : last);
  return isWithin(wanted) ? wanted : last;
});

/** The group's accessible name: the caller's `aria-label`, else the localized range. */
const groupLabel = computed(
  () =>
    (attrs[AriaAttribute.Label] as string | undefined) ??
    locale.t(
      'HeatmapCalendarGrid.label',
      { from: rangeDate(range.value.first), to: rangeDate(range.value.last) },
      'Activity per day, {from} to {to}',
    ),
);

/** The grid tracks: the weekday column, then one column per week. */
const gridStyle = computed(() => ({
  gridTemplateColumns: `1.75rem repeat(${layout.value.weeks}, var(--heatmap-cell))`,
  gridTemplateRows: 'auto repeat(7, var(--heatmap-cell))',
}));

const classes = computed(() => cn('relative w-max max-w-full min-w-0', attrs.class as string | undefined));

/** Everything but `class` and `aria-label`, which land on the root's classes and on the group. */
const rest = computed(() => {
  const { class: _class, [AriaAttribute.Label]: _label, ...others } = attrs;
  return others;
});

/** Scrolls the newest week into view whenever the range gains or loses weeks. */
watch(() => layout.value.weeks, scrollToNewest, { flush: 'post' });

/**
 * Hides the tooltip on a press outside the grid and outside the card — on a touch screen a tap elsewhere moves no
 * focus, and a press on the card's own buttons must reach them.
 */
watch(
  () => hint.value !== null,
  (isShown, _wasShown, onCleanup) => {
    const page = el.value?.ownerDocument;
    if (!isShown || !page) return;
    const onPress = (event: PointerEvent): void => {
      const target = event.target as Node | null;
      if (!el.value?.contains(target) && !card.value?.contains(target)) hide();
    };
    page.addEventListener('pointerdown', onPress, true);
    onCleanup(() => page.removeEventListener('pointerdown', onPress, true));
  },
);

/* Escape hides the tooltip without moving focus. */
useEscape(hide, () => hint.value !== null);

onMounted(scrollToNewest);

/** The current ISO date in the runtime's time zone. */
function localToday(): CalendarHeatmapDate {
  const now = new Date();
  const parts = [now.getFullYear(), now.getMonth() + 1, now.getDate()].map((part, at) =>
    String(part).padStart(at === 0 ? YearDigits : TimeFieldWidth, '0'),
  );
  const decoded = TemporalCodecs.plainDate.decode(parts.join('-'));
  if (!decoded.ok) throw new Error('CalendarHeatmap: the runtime clock gave no calendar date.');
  return decoded.value;
}

/** Formats a day for the range label. */
function rangeDate(date: CalendarHeatmapDate): string {
  return formatters.value.date(Date.UTC(date.year, date.month - 1, date.day), { dateStyle: 'medium', timeZone: 'UTC' });
}

/** Formats a day for the label of a day the caller left out. */
function dayName(date: CalendarHeatmapDate): string {
  return formatters.value.date(Date.UTC(date.year, date.month - 1, date.day), {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric',
    timeZone: 'UTC',
  });
}

/** Resolves a day's drawing from its cell. */
function drawDay(date: CalendarHeatmapDate, column: number, row: number, cell: TCell | undefined): GridDay {
  const level = cell?.level ?? 0;
  const tone = cell?.tone;
  return {
    key: date.toString(),
    date,
    column,
    row,
    label: cell?.label ?? dayName(date),
    fill: (tone && HeatmapCalendarGridFills[tone][level]) || EmptyFill,
    split: cell?.split ? (HeatmapCalendarGridFills[cell.split][level] ?? EmptyFill) : undefined,
    mark: cell?.mark,
    markColour: markColour(tone, level),
  };
}

/** Scrolls the grid sideways to its newest week. */
function scrollToNewest(): void {
  const element = scroller.value;
  if (!element) return;
  element.scrollLeft = direction.value === Direction.Rtl ? -element.scrollWidth : element.scrollWidth;
}

/** Shows the shared tooltip at a day's cell; a pinned one stays open until a press elsewhere or Escape. */
function show(event: Event, day: GridDay, isPinned = false): void {
  const anchor = event.currentTarget as HTMLElement | null;
  if (anchor)
    hint.value = {
      key: day.key,
      date: day.date,
      label: day.label,
      cell: cellByDay.value.get(day.key),
      anchor,
      isPinned,
    };
}

/** Hides the shared tooltip. */
function hide(): void {
  hint.value = null;
}

/** Hides an unpinned tooltip; a card a finger opened outlives the day's blur, so a press on its buttons lands. */
function release(): void {
  if (!hint.value?.isPinned) hide();
}

/** Shows a day's tooltip under a hovering pointer; a finger shows it by tapping instead. */
function enter(event: PointerEvent, day: GridDay): void {
  if (event.pointerType !== TouchPointer) show(event, day);
}

/** Hides the tooltip when a hovering pointer leaves; a finger leaves at the end of every tap. */
function leave(event: PointerEvent): void {
  if (event.pointerType !== TouchPointer) release();
}

/** Records the pointer that pressed a day. */
function press(event: PointerEvent): void {
  pressedPointer = event.pointerType;
}

/**
 * Moves the tab stop to a day, then: a tap with a card shows the card held open and chooses nothing; a tap without one
 * chooses the day and shows its label; a click or a key chooses the day.
 */
function choose(event: MouseEvent, day: GridDay): void {
  const isTap = pressedPointer === TouchPointer;
  pressedPointer = '';
  activeKey.value = day.key;
  if (isTap && slots.tooltip) {
    show(event, day, true);
    return;
  }
  setSelected(selectedKey.value === day.key ? null : day.date);
  if (isTap) show(event, day);
}

/** Resolves the day an arrow key moves to; left and right swap under a right-to-left direction. */
function stepped(date: CalendarHeatmapDate, key: string): CalendarHeatmapDate | null {
  const step = ArrowSteps[key];
  if (step === undefined) return null;
  const isMirrored = direction.value === Direction.Rtl && Math.abs(step) === 7;
  return date.add({ days: isMirrored ? -step : step });
}

/** Moves the tab stop and the focus by arrow keys, Home and End, inside the range. */
async function move(event: KeyboardEvent, day: GridDay): Promise<void> {
  const { first, last } = range.value;
  const next = event.key === Key.Home ? first : event.key === Key.End ? last : stepped(day.date, event.key);
  if (!next) return;
  event.preventDefault();
  if (precedes(next, first) || precedes(last, next)) return;
  activeKey.value = next.toString();
  await nextTick();
  const target = el.value?.querySelector<HTMLElement>(`[data-date="${activeKey.value}"]`);
  target?.focus();
  target?.scrollIntoView?.({ block: 'nearest', inline: 'nearest' });
}

defineExpose({ el });
</script>

<template>
  <div ref="el" v-bind="rest" :class="classes">
    <div ref="scroller" class="overflow-x-auto overscroll-x-contain pb-1" tabindex="-1">
      <!-- 22px cells with 3px gaps below md, 20px with 4px gaps from md; a finger's reach grows by half a gap. -->
      <div
        role="group"
        :aria-label="groupLabel"
        class="grid w-max gap-[3px] p-1.5 [--coarse-hit-gap:3px] [--heatmap-cell:1.375rem] md:gap-1 md:[--coarse-hit-gap:4px] md:[--heatmap-cell:1.25rem]"
        :style="gridStyle"
      >
        <span
          v-for="month in layout.months"
          :key="month.key"
          aria-hidden="true"
          class="row-start-1 overflow-visible text-[0.6875rem] whitespace-nowrap text-muted-foreground"
          :style="{ gridColumn: `${month.column + 2} / span ${month.span}` }"
        >
          {{ monthNames[month.month - 1] }}
        </span>
        <span
          v-for="weekday in weekdayRows"
          :key="weekday.day"
          aria-hidden="true"
          class="sticky start-0 z-[1] col-start-1 flex items-center bg-card pe-1 text-[0.6875rem] text-muted-foreground"
          :style="{ gridRow: weekday.row + 2 }"
        >
          {{ weekday.label }}
        </span>
        <button
          v-for="day in layout.days"
          :key="day.key"
          type="button"
          v-bind="{ 'data-date': day.key }"
          :tabindex="day.key === tabStopKey ? 0 : -1"
          :aria-label="day.label"
          :aria-pressed="day.key === selectedKey"
          :aria-current="day.key === todayKey ? 'date' : undefined"
          class="relative flex size-(--heatmap-cell) items-center justify-center rounded-[3px] transition-[outline-color] forced-colors:forced-color-adjust-none focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-primary"
          :class="[
            day.fill,
            day.key === selectedKey && 'ring-2 ring-primary ring-offset-1 ring-offset-card',
            CoarseHitArea.After,
          ]"
          :style="{ gridColumn: day.column + 2, gridRow: day.row + 2 }"
          @pointerenter="enter($event, day)"
          @pointerleave="leave"
          @pointerdown="press"
          @click="choose($event, day)"
          @keydown="move($event, day)"
          @focus="show($event, day)"
          @blur="release"
        >
          <span
            v-if="day.split"
            aria-hidden="true"
            class="pointer-events-none absolute inset-0 rounded-[3px] [clip-path:polygon(100%_0,100%_100%,0_100%)]"
            :class="day.split"
          ></span>
          <svg
            v-if="day.mark === HeatmapCalendarGridMark.Cross"
            viewBox="0 0 8 8"
            aria-hidden="true"
            v-bind="{ 'data-mark': 'cross' }"
            class="relative size-2"
            :class="day.markColour"
          >
            <path d="M1.5 1.5l5 5M6.5 1.5l-5 5" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" />
          </svg>
          <svg
            v-else-if="day.mark === HeatmapCalendarGridMark.Half"
            viewBox="0 0 8 8"
            aria-hidden="true"
            v-bind="{ 'data-mark': 'half' }"
            class="relative size-2"
            :class="day.markColour"
          >
            <circle cx="4" cy="4" r="3" fill="none" stroke="currentColor" stroke-width="1.2" />
            <path d="M4 1a3 3 0 0 1 0 6z" fill="currentColor" />
          </svg>
          <template v-if="day.key === todayKey">
            <span
              v-if="day.key === selectedKey"
              aria-hidden="true"
              v-bind="{ 'data-today': 'dot' }"
              class="pointer-events-none absolute -end-1 -top-1 size-[7px] rounded-full bg-foreground shadow-[0_0_0_1.5px_var(--color-card)]"
              :class="isLive && 'motion-safe:animate-pulse'"
            ></span>
            <span
              v-else
              aria-hidden="true"
              v-bind="{ 'data-today': 'ring' }"
              class="pointer-events-none absolute inset-0 rounded-[3px] outline-[1.5px] outline-offset-[1.5px] outline-dashed outline-muted-foreground"
              :class="isLive && 'motion-safe:animate-pulse'"
            ></span>
          </template>
        </button>
      </div>
    </div>
    <Portal v-if="hint">
      <!-- One tooltip for every day, in the top layer, flipped and shifted to stay inside the viewport. A card a finger
           opened takes presses, for its buttons; any other passes them through. -->
      <AnchoredPositioner
        :anchor="hint.anchor"
        :placement="Placement.Top"
        :offset="6"
        :class="cn('z-tooltip', !hint.isPinned && 'pointer-events-none')"
      >
        <div
          v-if="slots.tooltip"
          ref="card"
          :role="hint.isPinned ? 'dialog' : 'tooltip'"
          :aria-label="hint.isPinned ? hint.label : undefined"
          v-bind="{ 'data-calendar-card': hint.isPinned ? 'touch' : 'pointer' }"
          class="max-w-[calc(100vw-1rem)] min-w-36 rounded-lg border border-border bg-popover px-3 py-2 text-xs text-popover-foreground shadow-md"
        >
          <slot name="tooltip" v-bind="{ day: hint.date, cell: hint.cell, isTouch: hint.isPinned }"></slot>
        </div>
        <div
          v-else
          role="tooltip"
          class="max-w-[calc(100vw-1rem)] rounded-md bg-foreground px-2 py-1 text-xs whitespace-nowrap text-background shadow-md"
        >
          {{ hint.label }}
        </div>
      </AnchoredPositioner>
    </Portal>
  </div>
</template>
