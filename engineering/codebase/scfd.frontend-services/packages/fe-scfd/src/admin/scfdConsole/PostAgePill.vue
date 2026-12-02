<script setup lang="ts">
import { computed, type Component } from 'vue';
import { CalendarCheck, FilePlus, FolderDown, FolderSync } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea, Size } from '@wow-two-beta/fe/foundation/styles';
import { InertPill, type InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { ageOf, agoOf, eventDatesOf } from './SourceWords';
import { PostDateKind } from './PostDateKind';

const PostDates: Record<PostDateKind, { label: string; icon: Component }> = {
  [PostDateKind.Posted]: { label: 'Posted', icon: FilePlus },
  [PostDateKind.Collected]: { label: 'Collected', icon: FolderDown },
  [PostDateKind.Updated]: { label: 'Updated', icon: FolderSync },
  [PostDateKind.Available]: { label: 'Available from', icon: CalendarCheck },
};

/** One of a post's dates as the SDK pill at `md`, its exact age in the tooltip; the caller picks the variant. */
defineOptions({ name: 'PostAgePill' });
const props = defineProps<{ at: string; kind: PostDateKind; variant: InertPillVariant }>();
const presentation = computed(() => PostDates[props.kind]);
const age = computed(() => {
  const now = new Date();
  if (props.kind === PostDateKind.Available) {
    const compact = eventDatesOf(props.at, undefined, now);
    return { compact, hint: `${presentation.value.label} ${props.at}` };
  }
  return { compact: ageOf(props.at, now, true), hint: `${presentation.value.label} ${agoOf(props.at, now)}` };
});
</script>

<template>
  <Tooltip v-if="age.compact && age.compact !== '—'" :content="age.hint" :open-delay="200">
    <InertPill
      :variant="props.variant"
      :size="Size.Md"
      class="relative z-10 shrink-0 tabular-nums focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ tabindex: 0, 'aria-label': age.hint, 'data-post-age': props.kind }"
    >
      <template #leading><Icon :icon="presentation.icon" /></template>
      <time :datetime="props.at">{{ age.compact }}</time>
    </InertPill>
  </Tooltip>
</template>
