<script setup lang="ts">
import { computed } from 'vue';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import type { SourceHarvestModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import HarvestPill from './HarvestPill.vue';
import LastHarvestIcon from './LastHarvestIcon.vue';
import { ageOf, dateTimeOf, lastHarvestNote, lastHarvestTone, statusWords, tipText, type TipLine } from './SourceWords';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';

/** Compact last-harvest age and result, with exact timing and an audit link for incomplete runs. */
defineOptions({ name: 'LastHarvestPill' });
const props = withDefaults(defineProps<{ harvest?: SourceHarvestModel; sourceId?: string; size?: 'sm' | 'md' }>(), {
  harvest: undefined,
  sourceId: undefined,
  size: 'sm',
});
const incomplete = computed(() => !!props.harvest && ['partial', 'failed', 'cancelled'].includes(props.harvest.status));
const text = computed(() => {
  const run = props.harvest;
  if (!run) return 'no harvest yet';
  if (run.status === 'running') return 'running';
  if (run.status === 'queued') return 'queued';
  return `${ageOf(run.at, undefined, true)} · ${run.newPosts} new${incomplete.value ? ` · ${statusWords(run.status)}` : ''}`;
});
/** The last run, one fact per line: what it is, when and how it ended, then what it found. */
const hint = computed<TipLine[]>(() => {
  const run = props.harvest;
  if (!run) return [{ text: 'This source has not been harvested yet' }];
  return [
    { text: 'Last harvest' },
    { text: [dateTimeOf(run.at), lastHarvestNote(run)].filter(Boolean).join(' · ') },
    { text: `${run.found} found` },
  ];
});
</script>

<template>
  <Tooltip :content="tipText(hint)" :open-delay="200">
    <template #content>
      <span v-for="(line, index) in hint" :key="index" class="block">{{ line.text }}</span>
    </template>
    <ConsoleLink
      v-if="incomplete && props.sourceId && props.harvest"
      :to="{ kind: 'source', id: props.sourceId, run: props.harvest.runId }"
      class="relative z-10 max-w-full rounded-full focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ 'aria-label': `${text}. Open run audit`, tabindex: 0 }"
    >
      <HarvestPill
        :tone="props.harvest.status === 'failed' ? 'danger' : 'warning'"
        :size="props.size"
        wrap
        v-bind="{ 'data-pill': 'last-harvest' }"
      >
        <template #icon><LastHarvestIcon :status="props.harvest.status" /></template>
        <span>{{ text }}</span>
      </HarvestPill>
    </ConsoleLink>
    <HarvestPill
      v-else
      :tone="lastHarvestTone(props.harvest)"
      :size="props.size"
      wrap
      class="relative z-10 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ 'data-pill': 'last-harvest', tabindex: 0 }"
    >
      <template #icon><LastHarvestIcon :status="props.harvest?.status" /></template>
      <span>{{ text }}</span>
    </HarvestPill>
  </Tooltip>
</template>
