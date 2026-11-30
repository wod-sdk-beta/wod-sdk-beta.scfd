<script lang="ts">
/** One tile: the value it stands for, its visible words, and whether it alone takes no taps. */
export interface ToggleTileOption {
  readonly value: string;
  readonly label: string;
  readonly isDisabled?: boolean;
}

/** The grid's track classes by column count, written out whole for Tailwind. @internal */
const ColumnClass = { 1: 'grid-cols-1', 2: 'grid-cols-2' } as const;
</script>

<script setup lang="ts">
import { computed } from 'vue';
import { Check } from 'lucide-vue-next';
import { Icon, Spinner } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';

/**
 * An on/off set of short labels as a grid of tiles, one or two columns and never more. Each tile is a native button
 * that states its state with `aria-pressed`: a selected tile is tinted in the primary tone and carries a filled check,
 * an unselected one stays plain with an empty ring. A tap emits `toggle(value, on)`, `on` being the state the tile asks
 * for; the grid holds no selection of its own, so the parent applies the change and passes the new `modelValue` back.
 * A tile listed in `pendingValues` spins in place of its check, reads `aria-busy` and takes no taps until it leaves
 * the list; `isDisabled` stops every tile, an option's own `isDisabled` stops that tile. Labels wrap inside their
 * tile. Tab, Enter and Space reach and press the tiles; under a coarse pointer each tile's hit area is at least 44px.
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
  { columns: 2, pendingValues: () => [], isDisabled: false },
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
          ? 'border-primary/45 bg-primary/12 text-primary-soft-foreground enabled:hover:bg-primary/18'
          : 'border-border bg-card text-foreground enabled:hover:bg-muted/50',
        isStopped(option) && !isPending(option) && 'opacity-50',
      ]"
      :disabled="isStopped(option) || isPending(option)"
      :aria-pressed="isOn(option)"
      :aria-busy="isPending(option) ? 'true' : undefined"
      v-bind="{ 'data-tile': option.value, 'data-pending': isPending(option) ? '' : undefined }"
      @click="press(option)"
    >
      <span
        aria-hidden="true"
        class="flex size-5 shrink-0 items-center justify-center rounded-full"
        :class="isOn(option) ? 'bg-primary text-primary-foreground' : 'border border-border bg-background text-primary'"
      >
        <Spinner v-if="isPending(option)" class="size-3.5" v-bind="{ 'data-tile-spinner': '' }" />
        <Icon v-else-if="isOn(option)" :icon="Check" :size="14" v-bind="{ 'data-tile-check': '' }" />
      </span>
      <span class="min-w-0 flex-1 wrap-break-word">{{ option.label }}</span>
    </button>
  </div>
</template>
