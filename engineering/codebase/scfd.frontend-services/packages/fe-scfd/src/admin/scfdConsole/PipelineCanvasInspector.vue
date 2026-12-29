<script setup lang="ts">
import { computed } from 'vue';
import { Card, InertPill } from '@wod-sdk-beta/fe/presentation/display';
import { CoarseHitArea, FocusRing, Padding } from '@wod-sdk-beta/fe/foundation/styles';
import type { RunModel } from '../../contracts/EngineModels';
import { formatNumber } from '../../to-extract/foundation/i18n/NumberFormatters';
import { FlowNodeKind } from '../../to-extract/presentation/display/flowCanvas';
import { consoleLocale, consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import { dateTimeOf } from './DateWords';
import { modelLabel } from './ModelAnswerWords';
import { OperationState } from './OperationState';
import { modelOfStage } from './PipelineActivity';
import { httpAnswerOf, stepFigures, type CanvasStage, type PipelineCanvasNode } from './PipelineCanvasPlan';
import { stepStateWords } from './PipelineCanvasWords';
import PipelineStageCard from './PipelineStageCard.vue';
import { CallModel, StepTones } from './PipelineSteps';
import { PipelineTab } from './PipelineTab';
import { PlaceKind } from './PlaceKind';
import { attemptTarget } from './RunAttempts';

/** What the open node of the canvas stands for: a step's figures, a queue, or its stage's own card. */
defineOptions({ name: 'PipelineCanvasInspector' });

const props = defineProps<{
  node: PipelineCanvasNode;
  /** The stage the node belongs to, with the run and the attempt its lane shows. */
  entry: CanvasStage;
  pipelineId: string;
  unavailableReason?: string | undefined;
  isRefreshing: boolean;
  /** Whether the stage card links to the stage's own page. */
  hasStageLink: boolean;
}>();
const emit = defineEmits<{ updated: [run?: RunModel] }>();

const words = computed(() => consoleTexts().pipelines.canvas.details);
/** The words of a step over the whole run. */
const wholeWords = computed(() => consoleTexts().pipelines.canvasRuns);
const step = computed(() => props.node.step);
const result = computed(() => step.value?.operation?.result);
const total = computed(() => step.value?.total);
const attempt = computed(() => (step.value?.operation ? props.entry.attempt : undefined));

/** How often the whole run carried the step out, by how it ended; a count of none is left out. */
const counts = computed(() => {
  const text = wholeWords.value.counts;
  const { completed, failed, skipped, interrupted, running } = total.value ?? {};
  return [
    { id: 'completed', label: text.completed, value: countWords(completed) },
    { id: 'failed', label: text.failed, value: countWords(failed) },
    { id: 'skipped', label: text.skipped, value: countWords(skipped) },
    { id: 'interrupted', label: text.interrupted, value: countWords(interrupted) },
    { id: 'running', label: text.running, value: props.entry.isActive ? countWords(running) : undefined },
  ];
});

function countWords(count?: number) {
  return count ? formatNumber(count, consoleLocale()) : undefined;
}

/** A step's figures, the ones it has. */
const figures = computed(() => {
  const text = words.value;
  if (props.node.kind === FlowNodeKind.Store) {
    const { pending, failed } = props.entry.stage;
    return [
      { id: 'waiting', label: text.waiting, value: String(pending ?? 0) },
      { id: 'failed', label: text.failed, value: String(failed ?? 0) },
    ];
  }
  const model = step.value?.key === CallModel ? modelOfStage(props.entry.stage) : undefined;
  const status = result.value?.httpStatus;
  const { elapsed, input, output } = step.value ? stepFigures(step.value) : {};
  const startedAt = (total.value ?? step.value?.operation)?.startedAtUtc;
  const finishedAt = total.value?.finishedAtUtc;
  return [
    { id: 'model', label: text.model, value: model && modelLabel(model) },
    ...counts.value,
    { id: 'started', label: text.started, value: startedAt && dateTimeOf(startedAt) },
    { id: 'finished', label: wholeWords.value.finished, value: finishedAt && dateTimeOf(finishedAt) },
    { id: 'duration', label: total.value ? wholeWords.value.totalTime : text.duration, value: elapsed },
    { id: 'input', label: text.input, value: input },
    { id: 'output', label: text.output, value: output },
    { id: 'response', label: text.response, value: status ? httpAnswerOf(status) : undefined },
    { id: 'target', label: text.target, value: attempt.value && attemptTarget(attempt.value.target) },
    { id: 'attempt', label: text.attempt, value: attempt.value && `#${attempt.value.attempt}` },
  ].filter((figure): figure is { id: string; label: string; value: string } => !!figure.value);
});

/** What the figures cannot say: the step's own message, or why it has none. */
const note = computed(() => {
  if (props.node.kind === FlowNodeKind.Store) return words.value.queueNote;
  if (step.value?.failure) return wholeWords.value.lastFailure(step.value.failure);
  if (step.value?.operation) return result.value?.message;
  if (total.value || step.value?.state === OperationState.Running) return undefined;
  const isWhole = !!props.entry.whole;
  if (step.value?.state === OperationState.Pending) return (isWhole ? wholeWords : words).value.pendingNote;
  if (step.value?.state === OperationState.Skipped) {
    return (isWhole ? wholeWords : words).value.notReachedNote;
  }
  return props.entry.run ? words.value.unknownNote : words.value.plannedNote;
});

/** Where the rest of the story is: the run's log, or the queue's own list. */
const more = computed(() => {
  const place = { kind: PlaceKind.Pipeline, id: props.pipelineId };
  if (props.node.kind === FlowNodeKind.Store) {
    return { label: words.value.openDiscoveries, to: { ...place, tab: PipelineTab.Discoveries } };
  }
  return props.entry.run && (step.value?.operation || total.value)
    ? { label: words.value.openLogs, to: { ...place, stage: props.entry.stage.type, run: props.entry.run.id } }
    : undefined;
});
</script>

<template>
  <PipelineStageCard
    v-if="node.kind === FlowNodeKind.Trigger"
    :key="entry.stage.type"
    :stage="entry.stage"
    :pipeline-id="pipelineId"
    :show-detail-link="hasStageLink"
    :is-refreshing="isRefreshing"
    v-bind="unavailableReason ? { unavailableReason } : {}"
    @updated="emit('updated', $event)"
  />
  <Card v-else :padding="Padding.Xl" class="grid min-w-0 gap-4">
    <div class="flex min-w-0 flex-wrap items-center gap-x-2.5 gap-y-1.5">
      <h2 class="min-w-0 text-lg font-semibold wrap-anywhere">{{ node.label }}</h2>
      <InertPill v-if="step" :variant="StepTones[step.state]">{{ stepStateWords(step.state) }}</InertPill>
    </div>
    <p
      v-if="note"
      class="text-sm wrap-anywhere"
      :class="step?.state === OperationState.Failed ? 'text-destructive' : 'text-muted-foreground'"
    >
      {{ note }}
    </p>
    <dl v-if="figures.length" class="grid grid-cols-[auto_minmax(0,1fr)] gap-x-4 gap-y-2 text-sm">
      <template v-for="figure in figures" :key="figure.id">
        <dt class="text-muted-foreground">{{ figure.label }}</dt>
        <dd class="text-right font-medium tabular-nums wrap-anywhere">{{ figure.value }}</dd>
      </template>
    </dl>
    <ConsoleLink
      v-if="more"
      :to="more.to"
      class="w-fit rounded-sm text-sm font-medium text-primary underline-offset-4 hover:underline"
      :class="['relative', CoarseHitArea.After, FocusRing.Default]"
    >
      {{ more.label }}
    </ConsoleLink>
  </Card>
</template>
