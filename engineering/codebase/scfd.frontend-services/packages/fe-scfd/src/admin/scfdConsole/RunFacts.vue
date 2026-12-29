<script setup lang="ts">
import { computed } from 'vue';
import { CoarseHitArea, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import type { RunModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import { consoleTexts } from './ConsoleLanguage';
import { runCounts } from './PipelineActivity';
import { durationWords, TriggerWords } from './PipelineSchedule';
import type { ConsolePlace } from './ScfdConsole';
import { agoOf, dateTimeOf } from './DateWords';

/** A run's facts in the figures row every run surface shares: when, how long, what queued it, what it did. */
defineOptions({ name: 'RunFacts' });
const props = defineProps<{
  run: RunModel;
  /** The run's own page; the time links there. Leave it out inside a link that already opens the run. */
  to?: ConsolePlace;
  /** A narrow place, such as a stage card or a history row: the requests stay on the run's page. */
  compact?: boolean;
}>();

const texts = computed(() => consoleTexts().runs);
const at = computed(() => props.run.startedAtUtc ?? props.run.queuedAtUtc);
const atLabel = computed(() => (props.run.startedAtUtc ? texts.value.facts.ran : texts.value.facts.queued));
/** The accessible name of the time when it links to the run. */
const openLabel = computed(() => {
  const { openRan, openQueued } = texts.value.facts;
  return (props.run.startedAtUtc ? openRan : openQueued)(dateTimeOf(at.value));
});
const figures = computed(() => {
  const { duration, trigger, result, requests } = texts.value.figures;
  return [
    { key: 'duration', label: duration, value: durationWords(props.run.startedAtUtc, props.run.finishedAtUtc) },
    { key: 'trigger', label: trigger, value: TriggerWords[props.run.triggerType] },
    { key: 'result', label: result, value: runCounts(props.run) },
    { key: 'requests', label: requests, value: props.compact ? undefined : String(props.run.requests) },
  ].filter((figure): figure is { key: string; label: string; value: string } => !!figure.value);
});
</script>

<template>
  <dl class="flex min-w-0 flex-wrap gap-x-5 gap-y-1 text-xs" v-bind="{ 'data-run-facts': '' }">
    <div class="flex min-w-0 flex-wrap gap-x-1.5" v-bind="{ 'data-fact': 'ran' }">
      <dt class="text-muted-foreground">{{ atLabel }}</dt>
      <dd class="min-w-0 font-semibold tabular-nums">
        <ConsoleLink
          v-if="to"
          :to="to"
          class="rounded-sm text-primary underline-offset-4 hover:underline"
          :class="['relative', CoarseHitArea.After, FocusRing.Default]"
          v-bind="{ 'aria-label': openLabel }"
        >
          <time :datetime="at" :title="agoOf(at)">{{ dateTimeOf(at) }}</time>
        </ConsoleLink>
        <time v-else :datetime="at" :title="agoOf(at)">{{ dateTimeOf(at) }}</time>
      </dd>
    </div>
    <div
      v-for="figure in figures"
      :key="figure.key"
      class="flex min-w-0 flex-wrap gap-x-1.5"
      v-bind="{ 'data-fact': figure.key }"
    >
      <dt class="text-muted-foreground">{{ figure.label }}</dt>
      <dd class="min-w-0 font-semibold tabular-nums wrap-anywhere">{{ figure.value }}</dd>
    </div>
  </dl>
</template>
