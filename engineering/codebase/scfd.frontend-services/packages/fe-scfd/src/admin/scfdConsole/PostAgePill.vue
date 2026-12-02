<script setup lang="ts">
import { computed } from 'vue';
import { CalendarCheck, FilePlus, FolderDown, FolderSync } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import { InertPill, type InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { ageOf, agoOf, eventDatesOf } from './SourceWords';

const PostDates = {
  posted: { label: 'Posted', icon: FilePlus },
  collected: { label: 'Collected', icon: FolderDown },
  updated: { label: 'Updated', icon: FolderSync },
  available: { label: 'Available from', icon: CalendarCheck },
} as const;

/** One of a post's dates as the SDK pill at `md`, its exact age in the tooltip; the caller picks the variant. */
defineOptions({ name: 'PostAgePill' });
const props = defineProps<{ at: string; kind: keyof typeof PostDates; variant: InertPillVariant }>();
const presentation = computed(() => PostDates[props.kind]);
const age = computed(() => {
  const now = new Date();
  if (props.kind === 'available') {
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
      size="md"
      class="relative z-10 shrink-0 tabular-nums focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ tabindex: 0, 'aria-label': age.hint, 'data-post-age': props.kind }"
    >
      <template #leading><Icon :icon="presentation.icon" /></template>
      <time :datetime="props.at">{{ age.compact }}</time>
    </InertPill>
  </Tooltip>
</template>
