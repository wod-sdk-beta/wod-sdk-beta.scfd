<script setup lang="ts">
import { computed } from 'vue';
import { InertPill } from '@wod-sdk-beta/fe/presentation/display';
import type { RunStepModel } from '../../contracts/PipelineStagesModel';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { RunsTexts } from './texts/runs/RunsTexts';
import { OperationState } from './OperationState';
import { stepCounts, stepFigures } from './PipelineCanvasPlan';
import { stepStateWords } from './PipelineCanvasWords';
import { runStepsOf, StepTones } from './PipelineSteps';

/** What each step of a run did over all its attempts: where it stands, how often it ended how, and what went through. */
defineOptions({ name: 'RunStepTotals' });

const props = defineProps<{
  /** The run's steps, in the order they first started. */
  totals: readonly RunStepModel[];
  /** Whether the run still goes on, so a step may be at work. */
  isActive: boolean;
}>();

const rows = computed(() => {
  const { totalTime } = PipelinesTexts.canvasRuns;
  const { input, output } = RunsTexts.figures;
  const steps = runStepsOf({ operationKeys: [], totals: props.totals, attempts: [], isActive: props.isActive });
  return steps.map((step) => {
    const figures = stepFigures(step);
    return {
      ...step,
      state: props.isActive && step.total?.running ? OperationState.Running : step.state,
      figures: [
        ...stepCounts(step.total, props.isActive),
        { id: 'duration', label: totalTime, value: figures.elapsed },
        { id: 'input', label: input, value: figures.input },
        { id: 'output', label: output, value: figures.output },
      ].filter((figure) => !!figure.value),
    };
  });
});
</script>

<template>
  <ul class="grid min-w-0 divide-y divide-border">
    <li v-for="step in rows" :key="step.id" class="grid min-w-0 gap-2 py-3">
      <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
        <span class="text-sm font-semibold wrap-anywhere" v-bind="{ 'data-step-total': step.key }">
          {{ step.label }}
        </span>
        <InertPill :variant="StepTones[step.state]">{{ stepStateWords(step.state) }}</InertPill>
      </div>
      <dl class="flex flex-wrap gap-x-5 gap-y-1 text-xs">
        <div v-for="figure in step.figures" :key="figure.id" class="flex min-w-0 gap-1.5">
          <dt class="text-muted-foreground">{{ figure.label }}</dt>
          <dd class="min-w-0 font-semibold tabular-nums wrap-anywhere">{{ figure.value }}</dd>
        </div>
      </dl>
    </li>
  </ul>
</template>
