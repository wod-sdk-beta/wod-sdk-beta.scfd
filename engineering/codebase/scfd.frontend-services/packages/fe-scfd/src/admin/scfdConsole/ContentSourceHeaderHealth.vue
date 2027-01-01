<script setup lang="ts">
import { computed } from 'vue';
import { FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type ContentSourceOverviewModel, ContentSourceCollectionStatus } from '../../contracts';
import {
  TooltipLines,
  tooltipLinesText,
  TooltipLineTone,
  type TooltipLine,
} from '../../to-extract/presentation/overlays/tooltipLines';
import {
  contentSourceRunState,
  contentSourceStateLabel,
  contentSourceUnavailableReason,
  platformInstanceTypeLabel,
} from './ContentSourcePresentation';
import { SourcesTexts } from './texts/sources/SourcesTexts';
import { whenOf } from './DateWords';
import { outcomeWords } from './RunWords';

/** The header's state line; its tooltip says what holds the source back. */
defineOptions({ name: 'ContentSourceHeaderHealth' });
const props = defineProps<{ source: ContentSourceOverviewModel; now: Date }>();

const unavailableReason = computed(() => contentSourceUnavailableReason(props.source));
const needsAttention = computed(
  () => contentSourceRunState(props.source) === ContentSourceCollectionStatus.NeedsAttention,
);
/** What holds the source back, one fact per line; empty while it reads normally, so its state line has no tooltip. */
const healthTip = computed<TooltipLine[]>(() => {
  if (unavailableReason.value) return [{ text: unavailableReason.value }];
  const { health } = props.source;
  const { pausedUntil, pauseReasonType: pauseReason, lastRefusal, consecutiveFailures = 0 } = health;
  const paused = !!pausedUntil && Date.parse(pausedUntil) > props.now.getTime();
  const successAt = props.source.lastSuccessfulPostFollowUpCapture?.at;
  const refused =
    !!lastRefusal &&
    Number.isFinite(Date.parse(lastRefusal.at)) &&
    !(Date.parse(successAt ?? '') >= Date.parse(lastRefusal.at));
  if (!paused && !refused) return [];
  const texts = SourcesTexts.header;
  const lines: TooltipLine[] = [];
  if (paused)
    lines.push({
      text: [texts.pausedUntil(whenOf(pausedUntil, props.now)), pauseReason && outcomeWords(pauseReason)]
        .filter(Boolean)
        .join(' · '),
      tone: TooltipLineTone.Warning,
    });
  if (refused)
    lines.push({
      text: [texts.refused(whenOf(lastRefusal.at, props.now)), outcomeWords(lastRefusal.outcomeType)]
        .filter(Boolean)
        .join(' · '),
      tone: TooltipLineTone.Danger,
    });
  if (consecutiveFailures > 0) lines.push({ text: texts.failuresInRow(consecutiveFailures) });
  return lines;
});
</script>

<template>
  <Tooltip :content="tooltipLinesText(healthTip)" :is-disabled="!healthTip.length" :open-delay="200">
    <template #content><TooltipLines :lines="healthTip" /></template>
    <p
      class="truncate text-xs font-medium"
      :class="[needsAttention ? 'text-warning-soft-foreground' : 'text-muted-foreground', FocusRing.Default]"
      v-bind="{
        'data-source-state': '',
        'data-tone': needsAttention ? TooltipLineTone.Warning : undefined,
        'data-source-health': healthTip.length ? '' : undefined,
        tabindex: healthTip.length ? 0 : undefined,
      }"
    >
      <span class="sr-only">{{ platformInstanceTypeLabel(props.source.platformInstanceType) }} ·</span>
      {{ contentSourceStateLabel(props.source) }}
    </p>
  </Tooltip>
</template>
