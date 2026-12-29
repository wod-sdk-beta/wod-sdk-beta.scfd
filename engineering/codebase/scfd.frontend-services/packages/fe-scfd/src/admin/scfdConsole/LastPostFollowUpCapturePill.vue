<script setup lang="ts">
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { computed } from 'vue';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type ContentSourcePostFollowUpCaptureModel, RunStatus } from '../../contracts';
import { TooltipLines, tooltipLinesText, type TooltipLine } from '../../to-extract/presentation/overlays/tooltipLines';

import ConsoleLink from './ConsoleLink.vue';
import { isActiveRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import { ContentSourceControlLabels } from './ContentSourceWords';
import LastPostFollowUpCaptureIcon from './LastPostFollowUpCaptureIcon.vue';
import { ageOf, dateTimeOf } from './DateWords';
import { lastPostFollowUpCaptureNote, lastPostFollowUpCaptureTone, statusWords } from './RunWords';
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
const texts = computed(() => consoleTexts().runs);
const active = computed(() => !!props.collection && isActiveRun(props.collection));
/** The run ended short of a full collection. */
const incomplete = computed(
  () => !!props.collection && !active.value && props.collection.status !== RunStatus.Completed,
);
const text = computed(() => {
  const run = props.collection;
  if (!run) return ContentSourceControlLabels.NoCollectionYet;
  if (active.value) return statusWords(run.status);
  return [
    ageOf(run.at, undefined, true),
    texts.value.counts.added(run.newPosts),
    ...(incomplete.value ? [statusWords(run.status)] : []),
  ].join(' · ');
});
/** The last run, one fact per line: what it is, when and how it ended, then what it found. */
const hint = computed<TooltipLine[]>(() => {
  const run = props.collection;
  if (!run) return [{ text: texts.value.pill.notCollected }];
  return [
    { text: texts.value.pill.lastCollection },
    { text: [dateTimeOf(run.at), lastPostFollowUpCaptureNote(run)].filter(Boolean).join(' · ') },
    { text: texts.value.counts.found(run.found) },
  ];
});
</script>

<template>
  <Tooltip :content="tooltipLinesText(hint)" :open-delay="200">
    <template #content><TooltipLines :lines="hint" /></template>
    <ConsoleLink
      v-if="incomplete && props.contentSourceId && props.collection"
      :to="{ kind: PlaceKind.Source, id: props.contentSourceId, run: props.collection.runId }"
      class="relative z-10 max-w-full rounded-full"
      :class="[CoarseHitArea.After, FocusRing.Default]"
      v-bind="{ 'aria-label': texts.pill.openAudit(text), tabindex: 0 }"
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
      is-focusable
      class="relative z-10"
      :class="CoarseHitArea.After"
      v-bind="{ 'data-pill': 'last-collection' }"
    >
      <template #leading><LastPostFollowUpCaptureIcon :status="props.collection?.status" /></template>
      <span>{{ text }}</span>
    </InertPill>
  </Tooltip>
</template>
