<script setup lang="ts">
import { computed, shallowRef, ref, useId, watch } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { ScfdScopeConstants } from '../../contracts/ScfdScopeConstants';
import { type RunModel, PipelineStageKind } from '../../contracts';

import type { ScheduleModel } from '../../contracts/PipelineModel';

import type { PipelineStageModel, PipelineStageOptions } from '../../contracts/PipelineStagesModel';

import ConsoleLink from './ConsoleLink.vue';
import { UnansweredWrite } from './ConsoleRead';
import { failureText } from './FailureText';

import { useScfdConsole, type ConsolePlace } from './ScfdConsole';

import PillIcon from './PillIcon.vue';
import { activeRun } from './ConsoleFormat';
import { RunTones, WorkLabels } from './PipelineActivity';

import { gapWords, parallelWords, postBatchLimit, scheduleWords, walkWords } from './PipelineSchedule';

import PipelineStageSettings from './PipelineStageSettings.vue';
import { modelLabel } from './ProcessedWords';

import ProviderMark from './ProviderMark.vue';
import RunFacts from './RunFacts.vue';
import { clockOf, statusWords } from './ContentSourceWords';
import { CoarseHitArea, Padding, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { Glyph } from './PostGlyphs';

import { ButtonType } from '@wod-sdk-beta/fe/foundation/dom';
import { PlaceKind } from './PlaceKind';

/** Digits and nothing else. @internal */
const WholeNumber = /^[0-9]+$/;

const props = withDefaults(
  defineProps<{
    stage: PipelineStageModel;
    pipelineId: string;
    showDetailLink?: boolean;
    /** Why this host cannot run the source; the stored settings stay editable. */
    unavailableReason?: string;
    /** The stages are read back after a change; a new edit waits, so it builds on that change. */
    isRefreshing?: boolean;
  }>(),
  { showDetailLink: true, unavailableReason: undefined, isRefreshing: false },
);
const emit = defineEmits<{ updated: [run?: RunModel] }>();
const session = useScfdConsole();
const unavailableReasonId = useId();
/** Stage settings follow the server's rule: `pipelines:manage`. */
const canEdit = computed(
  () => (props.stage.isAvailable || !!props.unavailableReason) && session.can(ScfdScopeConstants.pipelinesManage),
);
const canRun = computed(
  () => props.stage.isAvailable && !props.stage.readinessError && session.can(ScfdScopeConstants.pipelinesRun),
);
/** An unavailable source keeps its Run now button, disabled, beside the reason. */
const showsRun = computed(
  () => canRun.value || (!!props.unavailableReason && session.can(ScfdScopeConstants.pipelinesRun)),
);
const submitted = shallowRef<RunModel>();
const executing = computed(() => activeRun(props.stage.runs) ?? submitted.value);
const latest = computed(() => executing.value ?? props.stage.runs[0]);
const sending = ref(false);
const busy = computed(() => sending.value || props.isRefreshing || session.pending.value);
const message = ref('');
const batchHint = useId();
const schedule = computed(() => props.stage.schedule);
const enabled = computed(() => props.stage.options.isDisabled !== true);
const name = computed(() => WorkLabels[props.stage.type]);
const savedBatch = ref(props.stage.options.batchSize);
const editedBatch = ref<string>();
const batchText = computed(() => editedBatch.value ?? String(savedBatch.value));
const batchLimit = computed(() =>
  props.stage.type === PipelineStageKind.PostPreviewCapture
    ? undefined
    : postBatchLimit(props.stage.type, props.stage.options.model),
);
const inputMax = computed(() => Math.max(batchLimit.value ?? 0, savedBatch.value));
const batchChanged = computed(
  () =>
    WholeNumber.test(batchText.value) &&
    Number(batchText.value) !== savedBatch.value &&
    Number(batchText.value) >= 1 &&
    Number(batchText.value) <= (batchLimit.value ?? 0),
);
const stageForSettings = computed(() => ({
  ...props.stage,
  options: { ...props.stage.options, batchSize: savedBatch.value },
}));
/** The latest run's own page: the stage's Logs view with the run selected. */
const latestPlace = computed<ConsolePlace | undefined>(() =>
  latest.value
    ? { kind: PlaceKind.Pipeline, id: props.pipelineId, stage: props.stage.type, run: latest.value.id }
    : undefined,
);
/** The stage's backlog: the items waiting, and the ones that failed once that part is above 0. */
const queueWords = computed(() => {
  const { pending, failed } = props.stage;
  if (pending === undefined) return undefined;
  return failed ? `${pending} queued · ${failed} failed` : `${pending} queued`;
});
const processing = computed(() => props.stage.type === PipelineStageKind.PostContentProcessing);
const model = computed(() => (processing.value ? props.stage.options.model?.trim() || undefined : undefined));
const processor = computed(() => {
  const key = props.stage.options.processor;
  return processing.value && key ? (props.stage.processorLabels?.[key] ?? key) : undefined;
});
/** The provider mark's tooltip: the processor and the prompt version it runs. */
const markLines = computed(() =>
  [
    processor.value,
    props.stage.options.promptVersion !== undefined ? `p${props.stage.options.promptVersion}` : undefined,
  ].filter((line): line is string => !!line),
);

watch(
  () => props.stage.options.batchSize,
  (size) => (savedBatch.value = size),
);

watch(
  () => props.stage.runs,
  (runs) => {
    if (submitted.value && runs.some((entry) => entry.id === submitted.value?.id)) submitted.value = undefined;
  },
);

function editBatch(event: Event) {
  const field = event.target as HTMLInputElement;
  const size = field.valueAsNumber;
  if (
    (field.value === '' && !field.validity.badInput) ||
    (WholeNumber.test(field.value) &&
      Number.isSafeInteger(size) &&
      size >= 1 &&
      (size <= (batchLimit.value ?? 0) || size === savedBatch.value))
  ) {
    editedBatch.value = field.value;
  } else {
    field.value = batchText.value;
  }
}

function restoreEmptyBatch() {
  if (editedBatch.value === '') editedBatch.value = undefined;
}

async function saveOptions(changes: Partial<PipelineStageOptions>) {
  if (!session.client.value || !canEdit.value || busy.value) return false;
  const fallback = {
    type: props.stage.type,
    modeType: 'manual' as const,
    isEnabled: false,
    timeZone: 'Asia/Tashkent',
  };
  const setting: Omit<ScheduleModel, 'id' | 'nextDueAtUtc'> & { id?: string; nextDueAtUtc?: string } = {
    ...(schedule.value ?? fallback),
  };
  delete setting.id;
  delete setting.nextDueAtUtc;
  const options = { ...(schedule.value?.stage ?? props.stage.options), batchSize: savedBatch.value };
  sending.value = true;
  message.value = '';
  try {
    const body = { ...setting, stage: { ...options, ...changes } };
    const result = await session.writeStage((api, signal) => api.pipelineStages.save(props.pipelineId, body, signal));
    if (result?.ok) return true;
    if (result) message.value = failureText(result.failure) || 'Stage could not be updated.';
    return false;
  } finally {
    sending.value = false;
  }
}

function batchSaved(size: number) {
  savedBatch.value = size;
  editedBatch.value = undefined;
  emit('updated');
}

async function saveBatch() {
  if (!batchChanged.value) return;
  const size = Number(batchText.value);
  if (await saveOptions({ batchSize: size })) batchSaved(size);
}

async function toggleStage() {
  if (await saveOptions({ isDisabled: enabled.value })) emit('updated');
}

async function run() {
  if (!session.client.value || props.unavailableReason || !enabled.value || busy.value || executing.value) return;
  sending.value = true;
  message.value = '';
  try {
    const result = await session.writeStage((api, signal) => api.startRun(props.pipelineId, props.stage.type, signal));
    if (result?.ok) {
      submitted.value = activeRun([result.value]);
      emit('updated', result.value);
    } else if (result) {
      message.value = failureText(result.failure) || 'The stage could not be queued.';
      // The run may be queued: the stages are read again before Run is offered.
      if (result.failure === UnansweredWrite) emit('updated');
    }
  } finally {
    sending.value = false;
  }
}
</script>

<template>
  <!-- One stage: its title, latest run and model on top, its settings stacked below, the actions at the foot. -->
  <article class="flex min-w-0 flex-col" :aria-label="name">
    <Card :padding="Padding.Xl" class="flex min-w-0 flex-1 flex-col gap-4">
      <header class="grid min-w-0 gap-2">
        <div class="flex flex-wrap items-center gap-2">
          <h2 class="text-lg font-semibold">
            <ConsoleLink
              v-if="showDetailLink"
              :to="{ kind: PlaceKind.Pipeline, id: pipelineId, stage: stage.type }"
              class="inline-flex items-center gap-1 text-primary underline-offset-4 hover:underline"
              :class="['relative', CoarseHitArea.After]"
              v-bind="{ 'aria-label': `Open ${name} pipeline` }"
            >
              {{ name }}
              <PillIcon :name="Glyph.ArrowRight" :size="14" />
            </ConsoleLink>
            <template v-else>{{ name }}</template>
          </h2>
          <InertPill v-if="latest" :variant="RunTones[latest.status]">
            {{ statusWords(latest.status) }}
          </InertPill>
          <InertPill v-if="!enabled" :variant="InertPillVariant.Neutral">disabled</InertPill>
        </div>
        <RunFacts v-if="latest" :run="latest" compact v-bind="latestPlace ? { to: latestPlace } : {}" />
        <p v-else class="text-xs text-muted-foreground">No runs yet.</p>
      </header>
      <div
        v-if="model || processor"
        class="flex min-w-0 flex-wrap items-center gap-2"
        v-bind="{ 'data-stage-model': '' }"
      >
        <ProviderMark v-if="model" :model="model" :lines="markLines" />
        <span v-if="model" class="min-w-0 text-sm font-medium wrap-anywhere">{{ modelLabel(model) }}</span>
        <InertPill
          v-if="processor"
          :variant="InertPillVariant.Outline"
          :size="Size.Lg"
          v-bind="{ 'data-stage-processor': '' }"
        >
          <template #leading><PillIcon :name="Glyph.Other" /></template>
          {{ processor.toLowerCase() }}
        </InertPill>
      </div>
      <div class="flex min-w-0 flex-col items-start gap-2">
        <form
          v-if="batchLimit !== undefined && canEdit"
          class="flex flex-wrap items-center gap-1.5"
          @submit.prevent="saveBatch"
        >
          <InertPill :variant="InertPillVariant.Outline" :size="Size.Lg" class="tabular-nums focus-within:border-ring">
            <template #leading><PillIcon :name="Glyph.All" /></template>
            <input
              type="number"
              inputmode="numeric"
              min="1"
              :max="inputMax"
              step="1"
              :value="batchText"
              :disabled="busy"
              :aria-label="`Batch size for ${name}`"
              :aria-describedby="batchHint"
              class="w-12 bg-transparent pl-1 focus-visible:outline-hidden"
              @input="editBatch"
              @blur="restoreEmptyBatch"
              @keydown.esc.stop="editedBatch = undefined"
            />
            <span>posts per run</span>
          </InertPill>
          <span :id="batchHint" class="sr-only">1–{{ batchLimit }} posts per run. Press Enter to save.</span>
          <Button
            v-if="batchChanged"
            :type="ButtonType.Submit"
            :size="Size.Xs"
            :variant="ButtonVariant.Outline"
            :is-loading="busy"
          >
            Apply
          </Button>
        </form>
        <InertPill
          v-else-if="batchLimit !== undefined"
          :variant="InertPillVariant.Outline"
          :size="Size.Lg"
          class="tabular-nums"
        >
          <template #leading><PillIcon :name="Glyph.All" /></template>
          {{ savedBatch }} posts per run
        </InertPill>
        <PipelineStageSettings
          v-if="canEdit"
          :stage="stageForSettings"
          :pipeline-id="pipelineId"
          :is-disabled="busy"
          @saved="batchSaved"
        />
        <InertPill v-else :variant="InertPillVariant.Outline" :size="Size.Lg" is-wrapping>
          <template #leading><PillIcon :name="Glyph.Clock" /></template>
          {{ scheduleWords(schedule) }}
        </InertPill>
        <InertPill
          v-if="stage.type === PipelineStageKind.PostPreviewCapture"
          :variant="InertPillVariant.Outline"
          :size="Size.Lg"
        >
          <template #leading><PillIcon :name="Glyph.Section" /></template>
          {{ walkWords(stage.options.walkType) }}
        </InertPill>
        <InertPill
          v-if="stage.type !== PipelineStageKind.PostContentProcessing"
          :variant="InertPillVariant.Outline"
          :size="Size.Lg"
          class="tabular-nums"
        >
          <template #leading><PillIcon :name="Glyph.Clock" /></template>
          {{ gapWords(stage.options.gapMs) }}
        </InertPill>
        <InertPill
          v-if="stage.type === PipelineStageKind.PostFollowUpCapture && (stage.options.parallel ?? 1) > 1"
          :variant="InertPillVariant.Outline"
          :size="Size.Lg"
          class="tabular-nums"
        >
          <template #leading><PillIcon :name="Glyph.All" /></template>
          {{ parallelWords(stage.options.parallel ?? 1) }}
        </InertPill>
        <InertPill
          v-if="queueWords"
          :variant="InertPillVariant.Outline"
          :size="Size.Lg"
          class="tabular-nums"
          v-bind="{ 'data-stage-queue': '' }"
        >
          <template #leading><PillIcon :name="Glyph.Section" /></template>
          {{ queueWords }}
        </InertPill>
        <InertPill
          v-if="!unavailableReason && stage.isAvailable && enabled && schedule?.isEnabled && schedule.nextDueAtUtc"
          :variant="InertPillVariant.Outline"
          :size="Size.Lg"
        >
          <template #leading><PillIcon :name="Glyph.History" /></template>
          next {{ clockOf(schedule.nextDueAtUtc) }}
        </InertPill>
      </div>
      <p v-if="unavailableReason" :id="unavailableReasonId" class="text-sm text-muted-foreground">
        {{ unavailableReason }}
      </p>
      <p v-else-if="stage.readinessError" class="text-sm text-muted-foreground">{{ stage.readinessError }}</p>
      <p v-else-if="!stage.isAvailable" class="text-sm text-muted-foreground">
        {{
          stage.type === PipelineStageKind.PostPreviewCapture && !stage.catalog
            ? 'This section has no published discovery catalog.'
            : 'This stage is unavailable.'
        }}
      </p>
      <p v-if="message" class="text-sm text-destructive" role="alert">{{ message }}</p>
      <footer v-if="canEdit || showsRun" class="mt-auto flex flex-wrap items-center gap-2 border-t border-border pt-4">
        <Button
          v-if="canEdit"
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="busy"
          :aria-label="`${enabled ? 'Disable' : 'Enable'} ${name.toLowerCase()} stage`"
          @click="toggleStage"
        >
          {{ enabled ? 'Disable' : 'Enable' }}
        </Button>
        <Button
          v-if="showsRun"
          :size="Size.Sm"
          :is-disabled="!!unavailableReason || busy || !enabled || !!executing"
          :aria-label="`Run ${name.toLowerCase()} now`"
          :aria-describedby="unavailableReason ? unavailableReasonId : undefined"
          @click="run"
        >
          Run now
        </Button>
      </footer>
    </Card>
  </article>
</template>
