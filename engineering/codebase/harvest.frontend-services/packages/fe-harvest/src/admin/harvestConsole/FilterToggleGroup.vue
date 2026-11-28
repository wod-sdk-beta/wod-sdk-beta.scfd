<script setup lang="ts">
import { ToggleGroup, ToggleInput } from '@wow-two-beta/fe/presentation/forms';
import PillIcon from './PillIcon.vue';
import type { GlyphName } from './PostGlyphs';

/**
 * Filter chips with their counts. A chip without a count shows none, or a small pulsing stand-in while `isCounting`
 * says the counts are still on their way, so a list that has not loaded yet never reads as zero.
 *
 * Every chip is a labelled pill, under a mouse and under touch alike. The layout follows the width of the nearest
 * `@container/filters` (each panel's root): below 36rem the chips form one row that scrolls sideways; from 36rem they
 * wrap. The row keeps 4px above and below inside its scroll box, so a chip's focus ring and its 44px touch reach are
 * not cut. Touch changes nothing here.
 */
defineOptions({ name: 'FilterToggleGroup' });
const props = defineProps<{
  label: string;
  items: readonly {
    key: string;
    label: string;
    count?: number;
    icon: GlyphName;
    code?: string;
  }[];
  isCounting?: boolean;
}>();
const value = defineModel<string | null>({ required: true });
const named = (item: (typeof props.items)[number]) =>
  item.count === undefined ? item.label : `${item.label} ${item.count}`;
</script>

<template>
  <ToggleGroup
    :model-value="value"
    variant="pill"
    class="-my-1 max-w-full min-w-0 flex-nowrap gap-1.5 overflow-x-auto py-1 @xl/filters:flex-wrap @xl/filters:overflow-x-visible"
    v-bind="{ 'aria-label': props.label }"
    @update:model-value="value = typeof $event === 'string' ? $event : null"
  >
    <ToggleInput
      v-for="item in props.items"
      :key="item.key"
      :value="item.key"
      variant="solid"
      tone="neutral"
      class="min-h-9 min-w-9 shrink-0 gap-1.5 px-2.5 text-sm"
      v-bind="{ 'aria-label': named(item) }"
    >
      <PillIcon :name="item.icon" :size="15" />
      <span v-if="item.code" class="text-xs font-semibold uppercase" aria-hidden="true">{{ item.code }}</span>
      <span class="inline-flex items-center gap-1.5 whitespace-nowrap">
        {{ item.label }}
        <span v-if="item.count !== undefined" class="tabular-nums opacity-75">{{ item.count }}</span>
        <span
          v-else-if="props.isCounting"
          class="inline-block h-3 w-4 animate-pulse rounded bg-current opacity-25 motion-reduce:animate-none"
          aria-hidden="true"
          v-bind="{ 'data-count-stand-in': '' }"
        ></span>
      </span>
    </ToggleInput>
  </ToggleGroup>
</template>
