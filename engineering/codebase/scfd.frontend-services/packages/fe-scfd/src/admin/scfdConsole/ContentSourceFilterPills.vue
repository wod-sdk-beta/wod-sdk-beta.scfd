<script setup lang="ts">
import { computed, useTemplateRef, type ComponentPublicInstance } from 'vue';
import { ToggleGroup, ToggleInput, ToggleGroupVariant, ToggleInputVariant } from '@wod-sdk-beta/fe/presentation/forms';
import PillIcon from './PillIcon.vue';
import type { GlyphName } from './PostGlyphs';
import { scrollEdgeMask, useScrollEdges } from '../../to-extract/presentation/layout/scrollArea/UseScrollEdges';
import { Tone } from '@wod-sdk-beta/fe/foundation/styles';

/** A pill group for a filter bar, multi-value or single; an option no item would match stays, its icon dimmed. */
defineOptions({ name: 'ContentSourceFilterPills' });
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
/** No item would match the option, and it is not chosen: it stays in the strip, its icon dimmed. */
const isUnmatched = (item: (typeof props.items)[number]) => item.count === 0 && !model.value.includes(item.value);

const track = useTemplateRef<ComponentPublicInstance>('track');
const scroller = computed(() => track.value?.$el as HTMLElement | undefined);
const edges = useScrollEdges(scroller);
const mask = computed(() => scrollEdgeMask({ left: edges.left.value, right: edges.right.value }));
</script>

<template>
  <ToggleGroup
    ref="track"
    :is-multiple="!isSingle"
    :variant="ToggleGroupVariant.Pill"
    :model-value="isSingle ? (model[0] ?? null) : model"
    class="h-10 max-w-full min-w-0 flex-nowrap items-center gap-1 overflow-x-auto overscroll-x-contain rounded-full border border-input bg-field p-0.75 pointer-coarse:min-h-11 [--coarse-hit-gap-x:6px] [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
    :style="mask ? { maskImage: mask, WebkitMaskImage: mask } : undefined"
    v-bind="{ 'aria-label': props.label, 'data-touch-change': 'filter-pills' }"
    @update:model-value="choose"
  >
    <ToggleInput
      v-for="item in items"
      :key="item.value"
      :value="item.value"
      :variant="ToggleInputVariant.Ghost"
      :tone="Tone.Neutral"
      class="h-8 shrink-0 gap-1.5 px-2.5 text-sm text-muted-foreground hover:text-foreground data-[pressed=true]:bg-foreground data-[pressed=true]:text-background pointer-coarse:min-h-9"
      v-bind="{
        'aria-label': named(item),
        'data-filter-option': item.value,
        'data-unmatched': isUnmatched(item) ? '' : undefined,
        'data-touch-change': 'filter-pills',
      }"
    >
      <PillIcon :name="item.icon" :size="15" :class="{ 'opacity-40': isUnmatched(item) }" />
      <span class="inline-flex items-center gap-1.5 whitespace-nowrap">
        {{ item.label }}
        <span v-if="item.count !== undefined" class="text-xs tabular-nums">{{ item.count }}</span>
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
