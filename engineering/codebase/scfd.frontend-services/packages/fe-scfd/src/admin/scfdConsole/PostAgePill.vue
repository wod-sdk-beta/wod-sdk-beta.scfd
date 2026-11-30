<script setup lang="ts">
import { computed } from 'vue';
import { CalendarCheck, FilePlus, FolderDown, FolderSync } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import CollectionPill from './CollectionPill.vue';
import { ageOf, agoOf, eventDatesOf, type PillTone } from './SourceWords';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';

const PostDates = {
  posted: { label: 'Posted', icon: FilePlus },
  collected: { label: 'Collected', icon: FolderDown },
  updated: { label: 'Updated', icon: FolderSync },
  available: { label: 'Available from', icon: CalendarCheck },
} as const;

defineOptions({ name: 'PostAgePill' });
const props = defineProps<{ at: string; kind: keyof typeof PostDates; tone: PillTone }>();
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
    <CollectionPill
      :tone="props.tone"
      class="relative z-10 tabular-nums focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ tabindex: 0, 'aria-label': age.hint, 'data-post-age': props.kind }"
    >
      <template #icon><Icon :icon="presentation.icon" :size="12" class="shrink-0" /></template>
      <time :datetime="props.at">{{ age.compact }}</time>
    </CollectionPill>
  </Tooltip>
</template>
