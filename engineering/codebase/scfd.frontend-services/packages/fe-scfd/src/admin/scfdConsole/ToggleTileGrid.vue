<script lang="ts">
/** The tile columns when none is given. @internal */
const DefaultColumns = 2;

/** One tile: the value it stands for, its visible words, an optional short code, and whether it alone takes no taps. */
export interface ToggleTileOption {
  readonly value: string;
  readonly label: string;
  /** A short code the label stands for, shown in the tile as small muted text after the label. */
  readonly code?: string;
  readonly isDisabled?: boolean;
}

/** The grid's track classes by column count, written out whole for Tailwind. @internal */
const ColumnClass = { 1: 'grid-cols-1', 2: 'grid-cols-2' } as const;
</script>

<script setup lang="ts">
import { computed } from 'vue';
import { Spinner } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';

/**
 * An on/off set of short labels as a grid of outlined tiles, one or two columns and never more. Each tile is a
 * native button that states its state with `aria-pressed` and carries its label alone, with no checkbox, radio or
 * check ring: an unselected tile is a plain outlined cell, a selected one is highlighted in the primary tone -- a
 * primary border doubled by a 1px ring, so selection never rests on fill colour alone, over a primary tint. A tap emits
 * `toggle(value, on)`, `on` being the state the tile asks for; the grid holds no selection of its own, so the parent
 * applies the change and passes the new `modelValue` back. A tile listed in `pendingValues` shows a small spinner at
 * its trailing edge, reads `aria-busy` and takes no taps until it leaves the list; `isDisabled` stops every tile, an option's own `isDisabled` stops that tile. Labels wrap inside their
 * tile and display lowercase, as pill labels do; the option's own `label` is kept as given. Tab, Enter and Space reach and press the tiles; under a coarse pointer each tile's hit area is at least 44px.
 * An option's `code` shows in its tile, after the label, as small muted text, so every pointer type sees it.
 * The group's accessible name comes from the caller's `aria-label` or `aria-labelledby`.
 *
 * SDK extraction candidate (dev-cycle Cycle 1): built here first, generic, and moved to `@wow-two-beta/fe` once the
 * developer approves how it looks.
 */
defineOptions({ name: 'ToggleTileGrid' });
const props = withDefaults(
  defineProps<{
    options: readonly ToggleTileOption[];
    /** The values of the selected tiles. */
    modelValue: readonly string[];
    columns?: 1 | 2;
    /** The values whose change is on its way. */
    pendingValues?: readonly string[];
    isDisabled?: boolean;
  }>(),
  { columns: DefaultColumns, pendingValues: () => [], isDisabled: false },
);
const emit = defineEmits<{ toggle: [value: string, on: boolean] }>();

/** Two columns at most, whatever a caller passes. */
const columnCount = computed(() => (props.columns === 1 ? 1 : 2));
const selected = computed(() => new Set(props.modelValue));
const pending = computed(() => new Set(props.pendingValues));

function isOn(option: ToggleTileOption) {
  return selected.value.has(option.value);
}
function isPending(option: ToggleTileOption) {
  return pending.value.has(option.value);
}
function isStopped(option: ToggleTileOption) {
  return props.isDisabled || option.isDisabled === true;
}

function press(option: ToggleTileOption) {
  if (isStopped(option) || isPending(option)) return;
  emit('toggle', option.value, !isOn(option));
}
</script>

<template>
  <div
    role="group"
    class="grid min-w-0 gap-2 [--coarse-hit-gap:10px]"
    :class="ColumnClass[columnCount]"
    v-bind="{ 'data-columns': columnCount }"
  >
    <button
      v-for="option in props.options"
      :key="option.value"
      type="button"
      class="relative flex min-h-10 w-full min-w-0 touch-manipulation items-center gap-2.5 rounded-xl border px-3 py-2 text-start text-sm font-medium transition-colors select-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring disabled:cursor-not-allowed"
      :class="[
        CoarseHitArea.After,
        isOn(option)
          ? 'border-primary bg-primary/12 text-primary-soft-foreground ring-1 ring-primary enabled:hover:bg-primary/18'
          : 'border-border bg-card text-foreground enabled:hover:bg-muted/50',
        isStopped(option) && !isPending(option) && 'opacity-50',
      ]"
      :disabled="isStopped(option) || isPending(option)"
      :aria-pressed="isOn(option)"
      :aria-busy="isPending(option) ? 'true' : undefined"
      v-bind="{ 'data-tile': option.value, 'data-pending': isPending(option) ? '' : undefined }"
      @click="press(option)"
    >
      <span class="min-w-0 flex-1 wrap-break-word" v-bind="{ 'data-tile-label': '' }">
        {{ option.label.toLowerCase() }}
      </span>
      <span
        v-if="option.code"
        class="shrink-0 text-xs font-normal text-muted-foreground"
        v-bind="{ 'data-tile-code': '' }"
      >
        {{ option.code }}
      </span>
      <Spinner
        v-if="isPending(option)"
        aria-hidden="true"
        class="size-3.5 shrink-0"
        v-bind="{ 'data-tile-spinner': '' }"
      />
    </button>
  </div>
</template>
