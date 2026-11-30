<script setup lang="ts">
import { ToggleGroup, ToggleInput } from '@wow-two-beta/fe/presentation/forms';
import PillIcon from './PillIcon.vue';
import type { GlyphName } from './PostGlyphs';

/**
 * A pill group for the source filter bar, multi-value or single (the sort). Each pill names its option, with its
 * count when it has one; an option no post would match stays, dimmed, so the strip never reflows as counts change.
 *
 * Layout: one rounded field-height track, like a segmented control, with smaller option pills inset 4px from its outer
 * edge on every side (1px border + 3px padding around a 32px pill in the 40px track) and 4px apart. An option has no
 * border of its own: ghost and muted at rest, filled when selected. The pills never wrap; the bar decides when a
 * group is too wide and swaps it for its dropdown.
 *
 * Touch: the track grows to 44px like the fields beside it and the pills to 36px, so the inset stays 4px. Each pill's
 * 44px hit area reaches the track's edge, and `--coarse-hit-gap-x` (the 4px gap plus two 1px borders) keeps it off
 * its neighbours'.
 */
defineOptions({ name: 'SourceFilterPills' });
const props = defineProps<{
  label: string;
  items: readonly { value: string; label: string; count?: number; icon: GlyphName }[];
  /** One value that cannot be cleared, for the sort; otherwise any number, none included. */
  isSingle?: boolean;
}>();
const model = defineModel<readonly string[]>({ required: true });

function choose(value: string | readonly string[] | null) {
  if (props.isSingle) {
    if (typeof value === 'string') model.value = [value];
    return;
  }
  model.value = value === null ? [] : typeof value === 'string' ? [value] : [...value];
}
const named = (item: (typeof props.items)[number]) =>
  item.count === undefined ? item.label : `${item.label} ${item.count}`;
</script>

<template>
  <ToggleGroup
    :type="isSingle ? 'single' : 'multi'"
    variant="pill"
    :model-value="isSingle ? (model[0] ?? null) : model"
    class="h-10 shrink-0 flex-nowrap items-center gap-1 rounded-full border border-input bg-field p-0.75 pointer-coarse:h-11 [--coarse-hit-gap-x:6px]"
    v-bind="{ 'aria-label': props.label }"
    @update:model-value="choose"
  >
    <ToggleInput
      v-for="item in items"
      :key="item.value"
      :value="item.value"
      variant="ghost"
      tone="neutral"
      class="h-8 shrink-0 gap-1.5 px-2.5 text-sm text-muted-foreground hover:text-foreground data-[pressed=true]:bg-foreground data-[pressed=true]:text-background pointer-coarse:h-9"
      :class="{ 'opacity-60': item.count === 0 && !model.includes(item.value) }"
      v-bind="{ 'aria-label': named(item), 'data-filter-option': item.value }"
    >
      <PillIcon :name="item.icon" :size="15" />
      <span class="inline-flex items-center gap-1.5 whitespace-nowrap">
        {{ item.label }}
        <span v-if="item.count !== undefined" class="text-xs tabular-nums opacity-75">{{ item.count }}</span>
      </span>
    </ToggleInput>
  </ToggleGroup>
</template>
