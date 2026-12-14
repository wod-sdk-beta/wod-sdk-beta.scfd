<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed } from 'vue';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type ContentSourcePostFollowUpCaptureModel, RunStatus } from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import LastPostFollowUpCaptureIcon from './LastPostFollowUpCaptureIcon.vue';
import {
  ageOf,
  dateTimeOf,
  lastPostFollowUpCaptureNote,
  lastPostFollowUpCaptureTone,
  statusWords,
  tipText,
  type TipLine,
} from './ContentSourceWords';
import { CoarseHitArea, Size, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

/** Compact last-collection age and result, with exact timing and an audit link for incomplete runs. */
defineOptions({ name: 'LastPostFollowUpCapturePill' });
const props = withDefaults(
  defineProps<{
    collection?: ContentSourcePostFollowUpCaptureModel;
    contentSourceId?: string;
    size?: Extract<Size, 'sm' | 'md'>;
  }>(),
  {
    collection: undefined,
    contentSourceId: undefined,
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
      v-if="incomplete && props.contentSourceId && props.collection"
      :to="{ kind: PlaceKind.Source, id: props.contentSourceId, run: props.collection.runId }"
      class="relative z-10 max-w-full rounded-full"
      :class="[CoarseHitArea.After, FocusRing.Default]"
      v-bind="{ 'aria-label': `${text}. Open run audit`, tabindex: 0 }"
    >
      <InertPill
        :variant="props.collection.status === RunStatus.Failed ? InertPillVariant.Danger : InertPillVariant.Warning"
        :size="props.size"
        is-wrapping
        v-bind="{ 'data-pill': 'last-collection' }"
      >
        <template #leading><LastPostFollowUpCaptureIcon :status="props.collection.status" /></template>
        <span>{{ text }}</span>
      </InertPill>
    </ConsoleLink>
    <InertPill
      v-else
      :variant="lastPostFollowUpCaptureTone(props.collection)"
      :size="props.size"
      is-wrapping
      class="relative z-10"
      :class="[CoarseHitArea.After, FocusRing.Default]"
      v-bind="{ 'data-pill': 'last-collection', tabindex: 0 }"
    >
      <template #leading><LastPostFollowUpCaptureIcon :status="props.collection?.status" /></template>
      <span>{{ text }}</span>
    </InertPill>
  </Tooltip>
</template>
