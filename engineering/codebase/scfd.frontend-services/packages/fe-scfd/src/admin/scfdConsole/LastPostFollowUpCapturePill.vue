<script setup lang="ts">
import { computed } from 'vue';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { type SourcePostFollowUpCaptureModel, RunStatus } from '../../contracts';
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
  PillTone,
} from './SourceWords';
import { CoarseHitArea, Size } from '@wow-two-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

/** Compact last-collection age and result, with exact timing and an audit link for incomplete runs. */
defineOptions({ name: 'LastPostFollowUpCapturePill' });
const props = withDefaults(
  defineProps<{ collection?: SourcePostFollowUpCaptureModel; sourceId?: string; size?: Extract<Size, 'sm' | 'md'> }>(),
  {
    collection: undefined,
    sourceId: undefined,
    size: Size.Sm,
  },
);
/** The run statuses that end short of a full collection. @internal */
const IncompleteStatuses: readonly string[] = [RunStatus.Partial, RunStatus.Failed, RunStatus.Cancelled];
const incomplete = computed(() => !!props.collection && IncompleteStatuses.includes(props.collection.status));
const text = computed(() => {
  const run = props.collection;
  if (!run) return 'no collection yet';
  if (run.status === RunStatus.Running) return 'running';
  if (run.status === RunStatus.Queued) return 'queued';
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
      :to="{ kind: PlaceKind.Source, id: props.sourceId, run: props.collection.runId }"
      class="relative z-10 max-w-full rounded-full focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
      :class="CoarseHitArea.After"
      v-bind="{ 'aria-label': `${text}. Open run audit`, tabindex: 0 }"
    >
      <CollectionPill
        :tone="props.collection.status === RunStatus.Failed ? PillTone.Danger : PillTone.Warning"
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
