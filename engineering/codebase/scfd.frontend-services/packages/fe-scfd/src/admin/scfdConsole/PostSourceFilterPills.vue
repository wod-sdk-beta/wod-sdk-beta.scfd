<script setup lang="ts">
import { computed, useTemplateRef, type ComponentPublicInstance } from 'vue';
import { ToggleGroup, ToggleInput, ToggleGroupVariant, ToggleInputVariant } from '@wow-two-beta/fe/presentation/forms';
import PillIcon from './PillIcon.vue';
import type { GlyphName } from './PostGlyphs';
import { scrollEdgeMask, useScrollEdges } from './UseScrollEdges';
import { Tone } from '@wow-two-beta/fe/foundation/styles';

/**
 * A pill group for a filter bar, multi-value or single (the sort, or a list's one facet). Each pill names its option,
 * with its count when it has one; an option no item would match stays, dimmed, so the strip never reflows as counts
 * change. An option without a count shows a small pulsing stand-in while `isCounting` says the counts are still on
 * their way, so a list that has not loaded yet never reads as zero.
 *
 * Layout: one rounded field-height track, like a segmented control, with smaller option pills inset 4px from its outer
 * edge on every side (1px border + 3px padding around a 32px pill in the 40px track) and 4px apart. An option has no
 * border of its own: ghost and muted at rest, filled when selected. The pills never wrap, and the track never grows
 * past its strip: when the strip is narrower than the pills (the sort group at 320px), the track shrinks to it and its
 * pills scroll sideways inside it, the edge with more to scroll to fading out, so the page never scrolls sideways. A
 * bar may still swap a wide group for its dropdown before that.
 *
 * Touch: the track grows to 44px like the fields beside it and the pills to 36px, so the inset stays 4px. Each pill's
 * 44px hit area reaches the track's edge, and `--coarse-hit-gap-x` (the 4px gap plus two 1px borders) keeps it off
 * its neighbours'.
 */
defineOptions({ name: 'PostSourceFilterPills' });
const props = defineProps<{
  label: string;
  items: readonly { value: string; label: string; count?: number; icon: GlyphName }[];
  /** One value that cannot be cleared, for the sort; otherwise any number, none included. */
  isSingle?: boolean;
  /** The counts are on their way: an option without one shows a stand-in, never a zero. */
  isCounting?: boolean;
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

const track = useTemplateRef<ComponentPublicInstance>('track');
const scroller = computed(() => track.value?.$el as HTMLElement | undefined);
const edges = useScrollEdges(scroller);
const mask = computed(() => scrollEdgeMask({ left: edges.left.value, right: edges.right.value }));
</script>

<template>
  <ToggleGroup
    ref="track"
    :type="isSingle ? 'single' : 'multi'"
    :variant="ToggleGroupVariant.Pill"
    :model-value="isSingle ? (model[0] ?? null) : model"
    class="h-10 max-w-full min-w-0 flex-nowrap items-center gap-1 overflow-x-auto overscroll-x-contain rounded-full border border-input bg-field p-0.75 pointer-coarse:h-11 [--coarse-hit-gap-x:6px] [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
    :style="mask ? { maskImage: mask, WebkitMaskImage: mask } : undefined"
    v-bind="{ 'aria-label': props.label }"
    @update:model-value="choose"
  >
    <ToggleInput
      v-for="item in items"
      :key="item.value"
      :value="item.value"
      :variant="ToggleInputVariant.Ghost"
      :tone="Tone.Neutral"
      class="h-8 shrink-0 gap-1.5 px-2.5 text-sm text-muted-foreground hover:text-foreground data-[pressed=true]:bg-foreground data-[pressed=true]:text-background pointer-coarse:h-9"
      :class="{ 'opacity-60': item.count === 0 && !model.includes(item.value) }"
      v-bind="{ 'aria-label': named(item), 'data-filter-option': item.value }"
    >
      <PillIcon :name="item.icon" :size="15" />
      <span class="inline-flex items-center gap-1.5 whitespace-nowrap">
        {{ item.label }}
        <span v-if="item.count !== undefined" class="text-xs tabular-nums opacity-75">{{ item.count }}</span>
        <span
          v-else-if="isCounting"
          class="inline-block h-3 w-4 animate-pulse rounded bg-current opacity-25 motion-reduce:animate-none"
          aria-hidden="true"
          v-bind="{ 'data-count-stand-in': '' }"
        ></span>
      </span>
    </ToggleInput>
  </ToggleGroup>
</template>
