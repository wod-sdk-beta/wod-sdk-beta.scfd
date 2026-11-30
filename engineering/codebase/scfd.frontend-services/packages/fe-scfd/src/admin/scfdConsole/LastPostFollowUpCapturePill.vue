<script setup lang="ts">
import { computed } from 'vue';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import type { SourcePostFollowUpCaptureModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import CollectionPill from './CollectionPill.vue';
import LastPostFollowUpCaptureIcon from './LastPostFollowUpCaptureIcon.vue';
import {
  ageOf,
  dateTimeOf,
  lastPostFollowUpCaptureNote,
  lastPostFollowUpCaptureTone,
  statusWords,
  tipText,
  type TipLine,
} from './SourceWords';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';

/** Compact last-collection age and result, with exact timing and an audit link for incomplete runs. */
defineOptions({ name: 'LastPostFollowUpCapturePill' });
const props = withDefaults(
  defineProps<{ collection?: SourcePostFollowUpCaptureModel; sourceId?: string; size?: 'sm' | 'md' }>(),
  {
    collection: undefined,
    sourceId: undefined,
    size: 'sm',
  },
);
const incomplete = computed(
  () => !!props.collection && ['partial', 'failed', 'cancelled'].includes(props.collection.status),
);
const text = computed(() => {
  const run = props.collection;
  if (!run) return 'no collection yet';
  if (run.status === 'running') return 'running';
  if (run.status === 'queued') return 'queued';
  return `${ageOf(run.at, undefined, true)} · ${run.newPosts} new${incomplete.value ? ` · ${statusWords(run.status)}` : ''}`;
});
/** The last run, one fact per line: what it is, when and how it ended, then what it found. */
const hint = computed<TipLine[]>(() => {
  const run = props.collection;
  if (!run) return [{ text: 'This source has not been collected yet' }];
  return [
    { text: 'Last collection' },
    { text: [dateTimeOf(run.at), lastPostFollowUpCaptureNote(run)].filter(Boolean).join(' · ') },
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
      v-if="incomplete && props.sourceId && props.collection"
      :to="{ kind: 'source', id: props.sourceId, run: props.collection.runId }"
      class="relative z-10 max-w-full rounded-full focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ 'aria-label': `${text}. Open run audit`, tabindex: 0 }"
    >
      <CollectionPill
        :tone="props.collection.status === 'failed' ? 'danger' : 'warning'"
        :size="props.size"
        wrap
        v-bind="{ 'data-pill': 'last-collection' }"
      >
        <template #icon><LastPostFollowUpCaptureIcon :status="props.collection.status" /></template>
        <span>{{ text }}</span>
      </CollectionPill>
    </ConsoleLink>
    <CollectionPill
      v-else
      :tone="lastPostFollowUpCaptureTone(props.collection)"
      :size="props.size"
      wrap
      class="relative z-10 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ 'data-pill': 'last-collection', tabindex: 0 }"
    >
      <template #icon><LastPostFollowUpCaptureIcon :status="props.collection?.status" /></template>
      <span>{{ text }}</span>
    </CollectionPill>
  </Tooltip>
</template>
