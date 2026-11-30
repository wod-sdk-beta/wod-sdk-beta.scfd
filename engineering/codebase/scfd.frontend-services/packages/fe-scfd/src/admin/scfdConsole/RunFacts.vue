<script setup lang="ts">
import { computed } from 'vue';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import type { RunModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import { runCounts } from './PipelineActivity';
import { durationWords, TriggerWords } from './PipelineSchedule';
import type { ConsolePlace } from './ScfdConsole';
import { agoOf, dateTimeOf } from './SourceWords';

/**
 * A run's facts in the figures row every run surface shares: when it ran (when it was queued, until it starts), how
 * long it took, what queued it and what it did. `to` links the time to the run; `compact` leaves out the requests.
 */
defineOptions({ name: 'RunFacts' });
const props = defineProps<{
  run: RunModel;
  /** The run's own page; the time links there. Leave it out inside a link that already opens the run. */
  to?: ConsolePlace;
  /** A narrow place, such as a stage card or a history row: the requests stay on the run's page. */
  compact?: boolean;
}>();

const at = computed(() => props.run.startedAtUtc ?? props.run.queuedAtUtc);
const atLabel = computed(() => (props.run.startedAtUtc ? 'Ran' : 'Queued'));
const figures = computed(() =>
  [
    { key: 'duration', label: 'Duration', value: durationWords(props.run.startedAtUtc, props.run.finishedAtUtc) },
    { key: 'trigger', label: 'Trigger', value: props.run.trigger ? TriggerWords[props.run.trigger] : undefined },
    { key: 'result', label: 'Result', value: runCounts(props.run) },
    { key: 'requests', label: 'Requests', value: props.compact ? undefined : String(props.run.requests) },
  ].filter((figure): figure is { key: string; label: string; value: string } => !!figure.value),
);
</script>

<template>
  <dl class="flex min-w-0 flex-wrap gap-x-5 gap-y-1 text-xs" v-bind="{ 'data-run-facts': '' }">
    <div class="flex gap-1.5" v-bind="{ 'data-fact': 'ran' }">
      <dt class="text-muted-foreground">{{ atLabel }}</dt>
      <dd class="font-semibold tabular-nums">
        <ConsoleLink
          v-if="to"
          :to="to"
          class="rounded-sm text-primary underline-offset-4 hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
          :class="['relative', CoarseHitArea.After]"
          v-bind="{ 'aria-label': `Open the run · ${atLabel.toLowerCase()} ${dateTimeOf(at)}` }"
        >
          <time :datetime="at" :title="agoOf(at)">{{ dateTimeOf(at) }}</time>
        </ConsoleLink>
        <time v-else :datetime="at" :title="agoOf(at)">{{ dateTimeOf(at) }}</time>
      </dd>
    </div>
    <div v-for="figure in figures" :key="figure.key" class="flex min-w-0 gap-1.5" v-bind="{ 'data-fact': figure.key }">
      <dt class="text-muted-foreground">{{ figure.label }}</dt>
      <dd class="min-w-0 font-semibold tabular-nums wrap-anywhere">{{ figure.value }}</dd>
    </div>
  </dl>
</template>
