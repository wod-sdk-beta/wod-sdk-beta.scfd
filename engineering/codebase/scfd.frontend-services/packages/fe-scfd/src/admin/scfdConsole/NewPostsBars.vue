<script setup lang="ts">
import { FocusRing } from '@wow-two-beta/fe/foundation/styles';
import { computed, ref } from 'vue';
import { trendDayOf } from './PostSourceWords';

/** The `direction` the browser reports for a right-to-left strip. @internal */
const RightToLeft = 'rtl';

/** The strip height when none is given (px). @internal */
const DefaultHeight = 28;

/** The bar width when none is given (px). @internal */
const DefaultBarWidth = 5;

/** The reach that already fills a coarse-pointer hit area (px). @internal */
const CoarseReach = 8;

/**
 * Daily post counts as one strip that reads by position, with an immediate date and value readout: the pointer, a tap
 * or the arrow keys pick the day. One target, not one per bar — 14 bars cannot each be 44px wide on a phone — so it is
 * a single tab stop and, under a coarse pointer, an invisible pseudo-element stretches its hit area to at least 44px
 * high while the strip keeps its drawn height, so the layout does not move.
 */
defineOptions({ name: 'NewPostsBars' });
const props = withDefaults(
  defineProps<{
    values: readonly number[];
    height?: number;
    barWidth?: number;
    fill?: boolean;
    max?: number;
    /** Reserves a line above the bars for the readout in a full chart. */
    showReadout?: boolean;
  }>(),
  { height: DefaultHeight, barWidth: DefaultBarWidth, fill: false, max: undefined, showReadout: false },
);
const day = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', timeZone: 'UTC' });
const top = computed(() => Math.max(1, props.max ?? 0, ...props.values));
const total = computed(() => props.values.reduce((sum, value) => sum + value, 0));
const columns = computed(() =>
  props.values.map((value, index) => ({
    value,
    height: value ? Math.max(3, (value / top.value) * props.height) : 2,
    text: `${day.format(trendDayOf(index, props.values.length))} · ${value} new ${value === 1 ? 'post' : 'posts'}`,
  })),
);
const last = computed(() => props.values.length - 1);
/** The coarse-pointer hit area above and below the strip: `-inset-y-2` lifts the default 28px to 44px; another height sets its own. */
const TouchTarget = 44;
const hitArea = computed(() => {
  const reach = Math.max(0, Math.ceil((TouchTarget - props.height) / 2));
  const base = "pointer-coarse:after:absolute pointer-coarse:after:inset-x-0 pointer-coarse:after:content-['']";
  if (reach === CoarseReach) return { class: `${base} pointer-coarse:after:-inset-y-2`, style: undefined };
  return { class: `${base} pointer-coarse:after:inset-y-(--posts-hit)`, style: { '--posts-hit': `-${reach}px` } };
});
/** The day under the pointer, and the day a tap or the keys picked while the strip has focus. */
const hovered = ref<number>();
const picked = ref<number>();
const current = computed(() => hovered.value ?? picked.value);
const readout = computed(() => (current.value === undefined ? undefined : columns.value[current.value]?.text));
/** What a screen reader hears: the picked day, else the latest. */
const announced = computed(() => columns.value[current.value ?? last.value]);

/** The day at the pointer's horizontal position along the strip. */
function dayAt(event: PointerEvent) {
  const strip = event.currentTarget as HTMLElement;
  const box = strip.getBoundingClientRect();
  if (!box.width) return last.value;
  const across = (event.clientX - box.left) / box.width;
  const ratio = getComputedStyle(strip).direction === RightToLeft ? 1 - across : across;
  return Math.min(last.value, Math.max(0, Math.floor(ratio * props.values.length)));
}
function look(event: PointerEvent) {
  hovered.value = dayAt(event);
}
function pick(event: PointerEvent) {
  look(event);
  picked.value = hovered.value;
}
function leave() {
  hovered.value = undefined;
}
function focusIn() {
  picked.value ??= last.value;
}
function move(event: KeyboardEvent) {
  const from = current.value ?? last.value;
  const steps: Record<string, number> = { ArrowLeft: from - 1, ArrowRight: from + 1, Home: 0, End: last.value };
  const next = steps[event.key];
  if (next === undefined) return;
  event.preventDefault();
  hovered.value = undefined;
  picked.value = Math.min(last.value, Math.max(0, next));
}
function clear() {
  hovered.value = undefined;
  picked.value = undefined;
}
</script>

<template>
  <div
    v-if="columns.length"
    class="relative z-10 min-w-0"
    :class="props.fill ? 'w-full' : ''"
    :style="{ width: props.fill ? undefined : `${columns.length * Math.ceil(props.barWidth * 1.6)}px` }"
  >
    <div
      v-if="props.showReadout"
      class="mb-2 min-h-5 text-sm font-medium tabular-nums text-muted-foreground"
      aria-hidden="true"
    >
      {{ readout ?? `${total} new ${total === 1 ? 'post' : 'posts'}` }}
    </div>
    <div
      v-else-if="readout"
      class="pointer-events-none absolute end-0 bottom-full mb-1 rounded-md border border-border bg-popover px-2 py-1 text-xs whitespace-nowrap text-popover-foreground shadow-md"
      aria-hidden="true"
    >
      {{ readout }}
    </div>
    <div
      class="relative flex min-w-0 touch-pan-y items-end rounded-sm"
      :class="[hitArea.class, FocusRing.Snug]"
      :style="hitArea.style"
      role="slider"
      tabindex="0"
      aria-orientation="horizontal"
      :aria-label="`New posts over ${props.values.length} days, ${total} in all`"
      :aria-valuemin="1"
      :aria-valuemax="props.values.length"
      :aria-valuenow="(current ?? last) + 1"
      :aria-valuetext="announced?.text"
      @pointerdown="pick"
      @pointermove="look"
      @pointerleave="leave"
      @pointercancel="leave"
      @focus="focusIn"
      @blur="clear"
      @keydown="move"
      @keydown.escape.stop="clear"
    >
      <span
        v-for="(column, index) in columns"
        :key="index"
        class="flex min-w-0 flex-1 items-end justify-center"
        :style="{ height: `${props.height}px` }"
        v-bind="{ 'data-day': index }"
      >
        <span
          class="w-[64%] rounded-[2px]"
          :class="[column.value ? 'bg-primary' : 'bg-border-strong/60', current === index ? 'ring-1 ring-ring' : '']"
          :style="{ height: `${column.height}px` }"
        ></span>
      </span>
    </div>
  </div>
</template>
