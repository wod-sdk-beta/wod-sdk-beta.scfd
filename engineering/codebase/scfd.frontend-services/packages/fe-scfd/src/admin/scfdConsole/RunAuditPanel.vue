<script setup lang="ts">
import { computed } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import type { RunModel } from '../../contracts/EngineModels';

import type { PipelineStageKind, RunAttemptModel } from '../../contracts/PipelineStagesModel';

import { wordsOfCode } from './CodeWords';
import { useScfdConsole, type ConsolePlace } from './ScfdConsole';

import BackLink from './BackLink.vue';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { RunsTexts } from './texts/runs/RunsTexts';
import { SharedTexts } from './texts/shared/SharedTexts';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { RunTones, StageOrder, workLabelOf } from './PipelineActivity';

import PipelineFlow from './PipelineFlow.vue';
import { durationWords } from './PipelineSchedule';

import ConsoleLink from './ConsoleLink.vue';
import RunFacts from './RunFacts.vue';
import RunStepTotals from './RunStepTotals.vue';
import { agoOf, dateTimeOf } from './DateWords';
import { statusWords } from './RunWords';
import { stopReasonWords } from './StopReasonWords';
import { webUrlOf } from './WebAddresses';
import { attemptChoicesOf, attemptKey, attemptOutcome, attemptTarget } from './RunAttempts';
import { RunAuditLimit, useRunAudit } from './UseRunAudit';

import { CoarseHitArea, Size, Padding, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { PipelineTab } from './PipelineTab';
import { PlaceKind } from './PlaceKind';

import { ContentSourceTab } from './ContentSourceTab';

/** An outcome that went well. @internal */
const SuccessOutcome = /^(ok|completed|succeeded|not_?modified|unchanged)$/i;

/** An outcome that neither went well nor failed. @internal */
const NeutralOutcome = /^(cancelled|skipped)$/i;

const props = defineProps<{
  contentSourceId: string;
  pipelineId?: string;
  runId?: string;
  stage?: PipelineStageKind;
  initialRun?: RunModel;
  embedded?: boolean;
  canvas?: boolean;
  operationKeys?: readonly string[];
  /** The model a Post Content Processing stage calls; the canvas draws its brand on the model call. */
  model?: string;
}>();

/** One work item's attempts: the final one, and the earlier ones newest first. */
interface AttemptGroup {
  readonly id: string;
  readonly final: RunAttemptModel;
  readonly previous: readonly RunAttemptModel[];
}
const session = useScfdConsole();
const texts = RunsTexts;
const { client, run, active, attempts, attempt, totals, selected, offset, failed, movePage, retry } = useRunAudit(
  () => ({ ...props, isCanvas: props.canvas, hasTotals: !props.canvas }),
);
const operations = computed(() => attempt.value?.operations ?? []);
const planned = computed(() => !active.value && !operations.value.length);
const attemptChoices = computed(() => attemptChoicesOf(attempts.value));
/** The attempts by work item, in the order the audit lists them; the highest attempt number is the final one. */
const groups = computed<AttemptGroup[]>(() => {
  const byItem = new Map<string, RunAttemptModel[]>();
  for (const row of attempts.value) {
    const rows = byItem.get(row.workItemId);
    if (rows) rows.push(row);
    else byItem.set(row.workItemId, [row]);
  }
  return [...byItem].map(([id, rows]) => {
    const [final, ...previous] = [...rows].sort((a, b) => b.attempt - a.attempt);
    return { id, final: final!, previous };
  });
});

/** The run on its stage's canvas; a run of other work has none. */
const canvasPlace = computed<ConsolePlace | undefined>(() => {
  const stage = StageOrder.find((kind) => kind === run.value?.type);
  return stage && !props.canvas
    ? {
        kind: PlaceKind.Pipeline,
        id: run.value!.pipelineId,
        stage,
        tab: PipelineTab.Canvas,
        canvasRuns: [run.value!.id],
      }
    : undefined;
});

/** An attempt's outcome as a pill reads it: lowercase, `running` until it ends. */
function outcomeWords(value?: string) {
  return attemptOutcome(value).toLowerCase();
}

/** An attempt's pill tint: running, a clean fetch, a stop nobody needs to read, or one to look at. */
function outcomeTone(value?: string): InertPillVariant {
  if (!value) return InertPillVariant.Info;
  if (SuccessOutcome.test(value)) return InertPillVariant.Success;
  if (NeutralOutcome.test(value)) return InertPillVariant.Neutral;
  return InertPillVariant.Warning;
}

/** A step's key in words; a stage that stands for its own step goes by the stage's name. */
function stepWords(step: string) {
  return wordsOfCode({ ...texts.work, ...texts.steps }, step);
}

/** The figures under an attempt: its step, when it started and for how long, the answer, finds and the next try. */
function attemptFigures(row: RunAttemptModel) {
  const { step, duration, response, found, retryAfter } = texts.figures;
  return [
    { key: 'step', label: step, value: stepWords(row.step) },
    { key: 'duration', label: duration, value: durationWords(row.startedAtUtc, row.finishedAtUtc) },
    { key: 'response', label: response, value: row.httpStatus ? `HTTP ${row.httpStatus}` : undefined },
    { key: 'found', label: found, value: row.discovered ? String(row.discovered) : undefined },
    { key: 'retry', label: retryAfter, value: row.retryAtUtc ? dateTimeOf(row.retryAtUtc) : undefined },
  ].filter((figure): figure is { key: string; label: string; value: string } => !!figure.value);
}

/** What an earlier attempt said, in one line: its answer and its message. */
function previousLine(row: RunAttemptModel) {
  return [row.httpStatus ? `HTTP ${row.httpStatus}` : undefined, row.message].filter(Boolean).join(' · ');
}
</script>

<template>
  <div class="grid min-w-0 gap-5">
    <BackLink
      v-if="!embedded"
      :to="{ kind: PlaceKind.Source, id: contentSourceId, tab: ContentSourceTab.Runs }"
      :label="texts.audit.runsOf(session.sourceName(contentSourceId))"
    />
    <p v-if="!client" class="text-sm text-muted-foreground" role="alert">
      {{ SharedTexts.notLoaded(texts.audit.read.audit) }}
    </p>
    <ReadFailure
      v-else-if="failed"
      :what="run ? texts.audit.read.details : texts.audit.read.audit"
      :state="ReadState.Unavailable"
      :retry="retry"
    />
    <p v-else-if="runId && !run" class="text-sm text-muted-foreground" role="status">{{ texts.audit.loading }}</p>
    <template v-if="run">
      <header class="grid min-w-0 gap-2">
        <div class="flex flex-wrap items-center gap-x-2.5 gap-y-1">
          <component
            :is="embedded ? 'h2' : 'h1'"
            :class="embedded ? 'text-lg font-semibold' : 'text-2xl font-semibold tracking-tight wrap-anywhere'"
          >
            {{ texts.audit.title(workLabelOf(run.type)) }}
          </component>
          <InertPill :variant="RunTones[run.status]" v-bind="{ 'aria-live': 'polite' }">
            {{ statusWords(run.status) }}
          </InertPill>
        </div>
        <div aria-live="polite"><RunFacts :run="run" /></div>
        <p v-if="run.completionReasonType || run.message" class="text-sm wrap-anywhere text-muted-foreground">
          {{
            [run.completionReasonType ? stopReasonWords(run.completionReasonType) : '', run.message]
              .filter(Boolean)
              .join(' · ')
          }}
        </p>
        <ConsoleLink
          v-if="canvasPlace && session.navigation.value"
          :to="canvasPlace"
          class="w-fit rounded-sm text-sm font-medium text-primary underline-offset-4 hover:underline"
          :class="['relative', CoarseHitArea.After, FocusRing.Default]"
        >
          {{ PipelinesTexts.canvasRuns.showOnCanvas }}
        </ConsoleLink>
      </header>
      <section v-if="totals.length" class="min-w-0" :aria-label="texts.audit.stepTotals">
        <component
          :is="embedded ? 'div' : Card"
          v-bind="embedded ? {} : { padding: Padding.Xl }"
          class="grid min-w-0 gap-3"
        >
          <component :is="embedded ? 'h3' : 'h2'" class="text-lg font-semibold">{{ texts.audit.stepTotals }}</component>
          <RunStepTotals :totals="totals" :is-active="active" />
        </component>
      </section>
      <section v-if="client && !canvas" class="min-w-0" :aria-label="texts.audit.stepAttempts">
        <component
          :is="embedded ? 'div' : Card"
          v-bind="embedded ? {} : { padding: Padding.Xl }"
          class="@container grid min-w-0 gap-3"
        >
          <component :is="embedded ? 'h3' : 'h2'" class="text-lg font-semibold">
            {{ texts.audit.stepAttempts }}
          </component>
          <p v-if="!attempts.length && !failed" class="text-sm text-muted-foreground">
            {{ active ? texts.audit.waiting : texts.audit.noneOnPage }}
          </p>
          <ul v-else-if="groups.length" class="grid min-w-0 divide-y divide-border">
            <li
              v-for="group in groups"
              :key="group.id"
              class="grid min-w-0 gap-2 py-3"
              v-bind="{ 'data-work-item': group.id }"
            >
              <div class="flex min-w-0 flex-wrap items-start justify-between gap-x-3 gap-y-2 [--coarse-hit-gap-y:10px]">
                <div class="grid min-w-0 flex-1 basis-48 gap-0.5">
                  <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
                    <span class="text-sm font-semibold wrap-anywhere">{{ attemptTarget(group.final.target) }}</span>
                    <InertPill :variant="outcomeTone(group.final.outcomeType)">
                      {{ outcomeWords(group.final.outcomeType) }}
                    </InertPill>
                    <InertPill
                      v-if="group.previous.length"
                      :variant="InertPillVariant.Outline"
                      v-bind="{ 'data-final-attempt': '' }"
                    >
                      {{ texts.audit.finalAttempt(group.final.attempt) }}
                    </InertPill>
                  </div>
                  <a
                    v-if="webUrlOf(group.final.target)"
                    :href="webUrlOf(group.final.target)"
                    target="_blank"
                    rel="noopener noreferrer"
                    class="w-fit rounded-sm text-xs wrap-anywhere text-muted-foreground [--coarse-hit-gap-y:24px] hover:text-foreground hover:underline"
                    :class="['relative', CoarseHitArea.After, FocusRing.Default]"
                  >
                    {{ group.final.target }}
                  </a>
                  <span
                    v-else-if="group.final.target !== attemptTarget(group.final.target)"
                    class="text-xs wrap-anywhere text-muted-foreground"
                  >
                    {{ group.final.target }}
                  </span>
                </div>
                <Button
                  v-if="group.final.operations?.length"
                  :size="Size.Sm"
                  :variant="ButtonVariant.Outline"
                  v-bind="{ 'aria-pressed': group.final === attempt }"
                  @click="selected = attemptKey(group.final)"
                >
                  {{ texts.audit.inspect }}
                </Button>
              </div>
              <dl class="flex flex-wrap gap-x-5 gap-y-1 text-xs">
                <div class="flex gap-1.5">
                  <dt class="text-muted-foreground">{{ texts.audit.started }}</dt>
                  <dd class="font-semibold tabular-nums">
                    <time :datetime="group.final.startedAtUtc" :title="agoOf(group.final.startedAtUtc)">
                      {{ dateTimeOf(group.final.startedAtUtc) }}
                    </time>
                  </dd>
                </div>
                <div v-for="figure in attemptFigures(group.final)" :key="figure.key" class="flex min-w-0 gap-1.5">
                  <dt class="text-muted-foreground">{{ figure.label }}</dt>
                  <dd class="min-w-0 font-semibold tabular-nums wrap-anywhere">{{ figure.value }}</dd>
                </div>
              </dl>
              <p v-if="group.final.message" class="text-sm wrap-anywhere text-muted-foreground">
                {{ group.final.message }}
              </p>
              <details v-if="group.previous.length" class="text-xs" v-bind="{ 'data-previous-attempts': '' }">
                <summary
                  class="w-fit cursor-pointer rounded-sm text-muted-foreground hover:text-foreground"
                  :class="['relative', CoarseHitArea.After, FocusRing.Default]"
                >
                  {{ texts.audit.previousAttempts(group.previous.length) }}
                </summary>
                <ul class="mt-2 grid gap-1.5">
                  <li
                    v-for="earlier in group.previous"
                    :key="attemptKey(earlier)"
                    class="grid min-w-0 gap-x-3 gap-y-1 rounded-lg border border-border px-3 py-2 @xl:grid-cols-[auto_auto_minmax(0,1fr)_auto] @xl:items-center"
                    v-bind="{ 'data-attempt': earlier.attempt }"
                  >
                    <span class="font-medium whitespace-nowrap tabular-nums">
                      {{ `#${earlier.attempt}` }} ·
                      <time :datetime="earlier.startedAtUtc" :title="agoOf(earlier.startedAtUtc)">
                        {{ dateTimeOf(earlier.startedAtUtc) }}
                      </time>
                    </span>
                    <InertPill :variant="outcomeTone(earlier.outcomeType)" class="w-fit">
                      {{ outcomeWords(earlier.outcomeType) }}
                    </InertPill>
                    <span class="min-w-0 break-words text-muted-foreground">{{ previousLine(earlier) }}</span>
                    <span class="flex flex-wrap items-center gap-2 tabular-nums">
                      {{ durationWords(earlier.startedAtUtc, earlier.finishedAtUtc) }}
                      <Button
                        v-if="earlier.operations?.length"
                        :size="Size.Xs"
                        :variant="ButtonVariant.Outline"
                        v-bind="{ 'aria-pressed': earlier === attempt }"
                        :aria-label="texts.audit.inspectAttempt(earlier.attempt)"
                        @click="selected = attemptKey(earlier)"
                      >
                        {{ texts.audit.inspect }}
                      </Button>
                    </span>
                  </li>
                </ul>
              </details>
            </li>
          </ul>
          <div v-if="offset || attempts.length === RunAuditLimit" class="flex gap-2">
            <Button :size="Size.Sm" :variant="ButtonVariant.Outline" :is-disabled="offset === 0" @click="movePage(-1)">
              {{ texts.audit.previousPage }}
            </Button>
            <Button
              :size="Size.Sm"
              :variant="ButtonVariant.Outline"
              :is-disabled="attempts.length < RunAuditLimit"
              @click="movePage(1)"
            >
              {{ texts.audit.nextPage }}
            </Button>
          </div>
        </component>
      </section>
    </template>
    <section
      v-if="canvas || operations.length"
      class="min-w-0"
      :aria-label="canvas ? texts.audit.canvas : texts.audit.operations"
    >
      <component
        :is="embedded && !canvas ? 'div' : Card"
        v-bind="embedded && !canvas ? {} : { padding: Padding.Xl }"
        class="grid min-w-0 grid-cols-1 gap-3"
      >
        <div class="flex flex-wrap items-center justify-between gap-3">
          <component :is="embedded ? 'h3' : 'h2'" class="text-lg font-semibold">
            {{ canvas ? (planned ? texts.audit.plannedSteps : texts.audit.pipelineSteps) : texts.audit.operations }}
          </component>
          <div v-if="canvas && attempts.length > 1" class="w-full min-w-0 sm:w-96">
            <ChoicePicker
              v-model="selected"
              :choices="attemptChoices"
              :label="texts.audit.attemptTarget"
              has-trigger-width
              is-searchable
            />
          </div>
        </div>
        <div v-if="attempt" class="grid min-w-0 gap-0.5 text-sm wrap-anywhere text-muted-foreground">
          <span>{{ texts.audit.attempt(attempt.target, attempt.attempt, outcomeWords(attempt.outcomeType)) }}</span>
          <span v-if="attempt.message">{{ attempt.message }}</span>
          <span v-if="attempt.retryAtUtc">{{ texts.audit.retryAt(dateTimeOf(attempt.retryAtUtc)) }}</span>
        </div>
        <PipelineFlow
          v-if="operations.length || operationKeys?.length"
          :key="attempt ? attemptKey(attempt) : 'plan'"
          :operation-keys="operationKeys ?? []"
          :operations="operations"
          :show-pending="planned || !attempt || !attempt.finishedAtUtc"
          :pending-state="planned ? 'planned' : 'pending'"
          v-bind="model ? { model } : {}"
        />
        <p v-else-if="attempt" class="text-sm text-muted-foreground">{{ texts.audit.outcomeOnly }}</p>
        <p v-else class="text-sm text-muted-foreground">{{ texts.audit.waitingForPlan }}</p>
        <div v-if="canvas && (offset || attempts.length === RunAuditLimit)" class="flex gap-2">
          <Button :size="Size.Sm" :variant="ButtonVariant.Outline" :is-disabled="offset === 0" @click="movePage(-1)">
            {{ texts.audit.newer }}
          </Button>
          <Button
            :size="Size.Sm"
            :variant="ButtonVariant.Outline"
            :is-disabled="attempts.length < RunAuditLimit"
            @click="movePage(1)"
          >
            {{ texts.audit.older }}
          </Button>
        </div>
      </component>
    </section>
  </div>
</template>
