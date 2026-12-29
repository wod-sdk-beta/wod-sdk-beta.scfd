<script setup lang="ts">
import { computed } from 'vue';
import { FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type ContentSourceOverviewModel, RunStatus } from '../../contracts';
import {
  TooltipLines,
  tooltipLinesText,
  TooltipLineTone,
  TooltipLineToneClass,
} from '../../to-extract/presentation/overlays/tooltipLines';
import { NextRunTiming } from './CollectionScheduleWords';
import { ContentSourceControlLabels } from './ContentSourceWords';
import { ageOf } from './DateWords';
import LastPostFollowUpCaptureIcon from './LastPostFollowUpCaptureIcon.vue';
import { lastPostFollowUpCaptureTone, statusWords } from './RunWords';
import { useContentSourceLastCollection } from './UseContentSourceLastCollection';
import { useContentSourceNextRun } from './UseContentSourceNextRun';

/** The header's last collection as read-only words: the run in flight, else the age of the last successful one. */
defineOptions({ name: 'ContentSourceHeaderReading' });
const props = defineProps<{ source: ContentSourceOverviewModel; now: Date }>();
const { last, live, success, hint } = useContentSourceLastCollection(
  () => props.source,
  () => props.now,
);
const { timing } = useContentSourceNextRun(
  () => props.source,
  () => props.now,
);

const lastFailed = computed(
  () => last.value?.status === RunStatus.Failed || lastPostFollowUpCaptureTone(last.value) === InertPillVariant.Danger,
);
const words = computed(() => {
  if (live.value) return statusWords(live.value.status);
  return success.value ? ageOf(success.value.at, props.now, true) : ContentSourceControlLabels.NoCollectionYet;
});
/** The words' colour: red after a failed latest run, else warning once the next run is late. */
const tone = computed(() => {
  if (lastFailed.value) return TooltipLineTone.Danger;
  return timing.value === NextRunTiming.Late && success.value && !live.value ? TooltipLineTone.Warning : undefined;
});
</script>

<template>
  <Tooltip :content="tooltipLinesText(hint)" :open-delay="200">
    <template #content><TooltipLines :lines="hint" /></template>
    <p
      class="flex h-[42px] min-w-0 items-center justify-center gap-1.5 rounded-full px-3 text-xs font-semibold whitespace-nowrap @min-[48rem]/source:max-w-44 @min-[48rem]/source:min-w-40"
      :class="[tone ? TooltipLineToneClass[tone] : 'text-muted-foreground', FocusRing.Default]"
      tabindex="0"
      v-bind="{ 'data-source-reading': '', 'data-tone': tone }"
    >
      <LastPostFollowUpCaptureIcon v-if="live || success" :status="live?.status" />
      <span class="min-w-0 truncate" :title="words">
        <span v-if="success && !live" class="sr-only">
          {{ ContentSourceControlLabels.LastSuccessfulCollection }}
        </span>
        {{ words }}
      </span>
    </p>
  </Tooltip>
</template>
