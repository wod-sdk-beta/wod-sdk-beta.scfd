<script setup lang="ts">
import { computed, type Component } from 'vue';
import { FolderSync } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { CoarseHitArea, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { InertPill, type InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { ageOf, agoOf } from './DateWords';
import { PostDateKind } from './PostDateKind';
import { Glyph, Glyphs } from './PostGlyphs';

const PostDates: Record<PostDateKind, { label: string; icon: Component }> = {
  [PostDateKind.Posted]: { label: 'Posted', icon: Glyphs[Glyph.Posted] },
  [PostDateKind.Collected]: { label: 'Collected', icon: Glyphs[Glyph.Collected] },
  [PostDateKind.Updated]: { label: 'Updated', icon: FolderSync },
  [PostDateKind.Removed]: { label: 'Removed', icon: Glyphs[Glyph.Deleted] },
};

/** One of a post's dates as the SDK pill at `md`, its exact age in the tooltip; the caller picks the variant. */
defineOptions({ name: 'PostAgePill' });
const props = defineProps<{ at: string; kind: PostDateKind; variant: InertPillVariant }>();
const presentation = computed(() => PostDates[props.kind]);
const age = computed(() => ageOf(props.at, undefined, true));
const hint = computed(() => `${presentation.value.label} ${agoOf(props.at)}`);
</script>

<template>
  <Tooltip v-if="age && age !== '—'" :content="hint" :open-delay="200">
    <InertPill
      :variant="props.variant"
      :size="Size.Md"
      is-focusable
      class="relative z-10 shrink-0 tabular-nums"
      :class="CoarseHitArea.After"
      v-bind="{ 'aria-label': hint, 'data-post-age': props.kind }"
    >
      <template #leading><Icon :icon="presentation.icon" /></template>
      <time :datetime="props.at">{{ age }}</time>
    </InertPill>
  </Tooltip>
</template>
