<script setup lang="ts">
import { InertPill } from '@wod-sdk-beta/fe/presentation/display';
import { FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { computed, ref } from 'vue';
import type { LucideIcon } from 'lucide-vue-next';
import { AiBrandMark } from '@wod-sdk-beta/fe/domain/aiBrands';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import type { RunOperationModel } from '../../contracts/PipelineStagesModel';
import { FlowNodeMarks } from '../../to-extract/presentation/display/flowCanvas';

import { consoleTexts } from './ConsoleLanguage';
import { modelLabel } from './ModelAnswerWords';

import { OperationState } from './OperationState';

import { stepStateWords } from './PipelineCanvasWords';
import { CallModel, operationElapsed, pipelineStepsOf, StepTones } from './PipelineSteps';

const props = defineProps<{
  operationKeys: readonly string[];
  operations: readonly RunOperationModel[];
  showPending: boolean;
  pendingState: 'planned' | 'pending';
  /** The model the stage calls; the model call draws its brand mark and names it in the step details. */
  model?: string;
}>();
const stateAppearance: Record<OperationState, { border: string; icon?: LucideIcon; color?: string }> = {
  [OperationState.Planned]: { border: 'border-border-strong' },
  [OperationState.Pending]: { border: 'border-border-strong' },
  [OperationState.Running]: {
    border: 'border-info',
    icon: FlowNodeMarks.running,
    color: 'text-info motion-safe:animate-spin',
  },
  [OperationState.Completed]: { border: 'border-success/70', icon: FlowNodeMarks.completed, color: 'text-success' },
  [OperationState.Failed]: { border: 'border-destructive', icon: FlowNodeMarks.failed, color: 'text-destructive' },
  [OperationState.Skipped]: {
    border: 'border-border-strong',
    icon: FlowNodeMarks.skipped,
    color: 'text-muted-foreground',
  },
  [OperationState.Interrupted]: { border: 'border-warning', icon: FlowNodeMarks.interrupted, color: 'text-warning' },
};

const texts = computed(() => consoleTexts().runs);
const steps = computed(() =>
  pipelineStepsOf({
    operationKeys: props.operationKeys,
    operations: props.operations,
    unrecorded: props.showPending ? props.pendingState : undefined,
  }).map((step) => ({ ...step, indicator: stateAppearance[step.state] })),
);

const selectedId = ref('');
const selected = computed(
  () =>
    steps.value.find((step) => step.id === selectedId.value) ??
    steps.value.find((step) => step.state === OperationState.Running || step.state === OperationState.Failed) ??
    steps.value[0],
);
const result = computed(() => selected.value?.operation?.result);
const selectedModel = computed(() =>
  selected.value?.key === CallModel && props.model ? modelLabel(props.model) : undefined,
);
/** Whether the selected step has a figure to list: its model, duration, counts or answer. */
const hasDetails = computed(
  () =>
    !!selectedModel.value ||
    !!selected.value?.operation?.finishedAtUtc ||
    result.value?.input != null ||
    result.value?.output != null ||
    !!result.value?.httpStatus,
);
</script>

<template>
  <div v-if="selected" class="@container min-w-0 overflow-hidden rounded-xl border border-border">
    <div class="grid min-w-0 @min-[36rem]:grid-cols-[minmax(0,1fr)_minmax(15rem,0.8fr)]">
      <div
        class="grid min-w-0 bg-background/80 p-4 sm:p-5"
        style="
          background-image: radial-gradient(
            circle,
            color-mix(in srgb, currentColor 16%, transparent) 1px,
            transparent 1px
          );
          background-size: 16px 16px;
        "
      >
        <ol :aria-label="texts.audit.pipelineSteps" class="grid w-full min-w-0 max-w-80 justify-self-center gap-3">
          <li v-for="(step, index) in steps" :key="step.id" class="relative min-w-0">
            <span
              v-if="index < steps.length - 1"
              aria-hidden="true"
              class="absolute top-10 -bottom-3 left-5 w-0.5 -translate-x-1/2"
              :class="step.state === OperationState.Completed ? 'bg-success/65' : 'bg-border-strong'"
            ></span>
            <button
              type="button"
              class="group relative grid w-full min-w-0 grid-cols-[2.5rem_minmax(0,1fr)] items-start gap-3 rounded-lg text-left"
              :class="FocusRing.Roomy"
              :aria-pressed="step === selected"
              v-bind="{ 'data-operation': step.key, 'data-state': step.state }"
              @click="selectedId = step.id"
            >
              <span
                class="relative grid size-10 shrink-0 place-items-center rounded-lg border bg-card transition-shadow"
                :class="[
                  step.indicator.border,
                  { 'ring-2 ring-primary/55 ring-offset-2 ring-offset-background': step === selected },
                ]"
              >
                <AiBrandMark
                  v-if="step.key === CallModel && model"
                  :model="model"
                  :size="20"
                  v-bind="{ 'data-step-brand': '' }"
                />
                <Icon v-else :icon="step.icon" :size="20" :class="step.color" />
                <span
                  v-if="index > 0"
                  aria-hidden="true"
                  class="absolute top-0 left-1/2 size-2 -translate-1/2 rounded-full border border-border-strong bg-card"
                ></span>
                <span
                  v-if="index < steps.length - 1"
                  aria-hidden="true"
                  class="absolute bottom-0 left-1/2 size-2 -translate-x-1/2 translate-y-1/2 rounded-full border border-border-strong bg-card"
                ></span>
                <span
                  v-if="step.indicator.icon"
                  class="absolute -right-1 -bottom-1 grid size-4 place-items-center rounded-full bg-card"
                >
                  <Icon :icon="step.indicator.icon" :size="14" :class="step.indicator.color" />
                </span>
              </span>
              <span class="min-w-0 self-center">
                <span
                  class="block text-sm font-semibold wrap-anywhere group-hover:text-primary"
                  :class="{ 'text-primary': step === selected }"
                >
                  {{ step.label }}
                </span>
                <span class="block text-xs tabular-nums text-muted-foreground">
                  <span class="inline-block first-letter:uppercase">{{ stepStateWords(step.state) }}</span>
                  <span v-if="step.operation?.finishedAtUtc" class="ms-1">
                    · {{ operationElapsed(step.operation) }}
                  </span>
                </span>
              </span>
            </button>
          </li>
        </ol>
      </div>
      <aside
        :aria-label="texts.stepDetails"
        class="min-w-0 border-t border-border bg-card/70 p-4 @min-[36rem]:border-t-0 @min-[36rem]:border-l sm:p-5"
      >
        <div class="flex flex-wrap items-center gap-x-2.5 gap-y-1.5">
          <h3 class="text-sm font-semibold wrap-anywhere">{{ selected.label }}</h3>
          <InertPill :variant="StepTones[selected.state]">{{ stepStateWords(selected.state) }}</InertPill>
        </div>
        <dl v-if="hasDetails" class="mt-3 grid grid-cols-[1fr_auto] gap-x-4 gap-y-2 text-sm tabular-nums">
          <template v-if="selectedModel">
            <dt class="text-muted-foreground">{{ texts.figures.model }}</dt>
            <dd class="text-right wrap-anywhere" :title="model">{{ selectedModel }}</dd>
          </template>
          <template v-if="selected.operation?.finishedAtUtc">
            <dt class="text-muted-foreground">{{ texts.figures.duration }}</dt>
            <dd class="text-right">{{ operationElapsed(selected.operation) }}</dd>
          </template>
          <template v-if="result?.input != null">
            <dt class="text-muted-foreground">{{ texts.figures.input }}</dt>
            <dd class="text-right">{{ result.input }}</dd>
          </template>
          <template v-if="result?.output != null">
            <dt class="text-muted-foreground">{{ texts.figures.output }}</dt>
            <dd class="text-right">{{ result.output }}</dd>
          </template>
          <template v-if="result?.httpStatus">
            <dt class="text-muted-foreground">{{ texts.figures.response }}</dt>
            <dd class="text-right">{{ `HTTP ${result.httpStatus}` }}</dd>
          </template>
        </dl>
        <p
          v-if="result?.message"
          class="mt-3 text-sm wrap-anywhere"
          :class="selected.state === OperationState.Failed ? 'text-destructive' : 'text-muted-foreground'"
        >
          {{ result.message }}
        </p>
      </aside>
    </div>
  </div>
</template>
