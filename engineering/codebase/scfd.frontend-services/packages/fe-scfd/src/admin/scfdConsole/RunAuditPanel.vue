<script setup lang="ts">
import { computed, ref, shallowRef, watch } from 'vue';
import { useEventListener } from '@wod-sdk-beta/fe/foundation/dom';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import type { RunModel } from '../../contracts/EngineModels';

import type { PipelineStageKind, RunAttemptModel } from '../../contracts/PipelineStagesModel';

import { useScfdConsole } from './ScfdConsole';

import BackLink from './BackLink.vue';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import { isActiveRun } from './ConsoleFormat';
import { createLatestRead, isReadKnown, settle, timed } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { RunTones, workLabelOf } from './PipelineActivity';

import PipelineFlow from './PipelineFlow.vue';
import { durationWords } from './PipelineSchedule';

import RunFacts from './RunFacts.vue';
import { agoOf, dateTimeOf } from './DateWords';
import { statusWords } from './RunWords';
import { stopReasonWords } from './StopReasonWords';
import { webUrlOf } from './WebAddresses';
import { PipelinePollMs } from './UsePipelineStages';

import { Size, Padding, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

import { ContentSourceTab } from './ContentSourceTab';

/** The query key of a fetched page's URL that carries its page number. @internal */
const PageQueryKey = 'page';

/** The boundary between a lower-case and an upper-case letter. @internal */
const CamelCaseBoundary = /([a-z])([A-Z])/g;

/** An outcome that went well. @internal */
const SuccessOutcome = /^(ok|completed|succeeded|not_?modified|unchanged)$/i;

/** An outcome that neither went well nor failed. @internal */
const NeutralOutcome = /^(cancelled|skipped)$/i;

/** Digits and nothing else. @internal */
const WholeNumber = /^\d+$/;

/** How often a canvas run is polled (ms). @internal */
const CanvasPollMs = 1000;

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
const client = computed(() => session.client.value?.pipelineStages);
const snapshot = shallowRef<RunModel>();
const attempts = shallowRef<readonly RunAttemptModel[]>([]);
const failed = ref(false);
/** The server forbids this caller the run, so no timer asks for it until somebody does or the tab is seen. */
let isForbidden = false;
const offset = ref(0);
const selected = ref('');
const limit = 100;

function matches(candidate: RunModel) {
  if (candidate.id !== props.runId || (props.stage && candidate.type !== props.stage)) return false;
  if (props.pipelineId) return candidate.pipelineId === props.pipelineId;
  // Without the pipelines nothing says whose run it is, and the server already checked that it may be read.
  const owner = session.pipelineOf(candidate.pipelineId);
  return owner ? owner.contentSourceId === props.contentSourceId : !isReadKnown(session.pipelineState.value);
}

const run = computed(() => {
  const value = snapshot.value ?? props.initialRun;
  return value && matches(value) ? value : undefined;
});
const active = computed(() => !!run.value && isActiveRun(run.value));
const attempt = computed(
  () =>
    attempts.value.find((row) => attemptKey(row) === selected.value) ??
    attempts.value.find((row) => !row.finishedAtUtc) ??
    attempts.value[0],
);
const operations = computed(() => attempt.value?.operations ?? []);
const planned = computed(() => !active.value && !operations.value.length);
const attemptChoices = computed(() => [
  { value: '', label: 'Follow latest attempt' },
  ...attempts.value.map((row) => {
    const label = `${targetLabel(row.target)} · #${row.attempt} · ${outcome(row.outcomeType)}`;
    return { value: attemptKey(row), label, text: `${label} ${row.target}` };
  }),
]);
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

watch(
  [() => props.runId, () => props.contentSourceId, () => props.pipelineId, () => session.client.value],
  () => {
    offset.value = 0;
    selected.value = '';
    snapshot.value = undefined;
    attempts.value = [];
  },
  { flush: 'sync' },
);

const read = createLatestRead(async (signal) => {
  const api = client.value;
  const { runId, canvas } = props;
  if (!api || !runId) return;
  const reading = timed(signal);
  const execution = await settle(() => api.run(runId, reading));
  if (signal.aborted) return;
  isForbidden = !execution.ok && execution.failure.status === HttpStatus.Forbidden;
  if (!execution.ok || !matches(execution.value)) {
    failed.value = true;
    return;
  }
  snapshot.value = execution.value;
  // Read the attempts after the status so a terminal snapshot includes its last finished step.
  const steps = await settle(() => api.audit(runId, offset.value, limit, reading, canvas));
  if (signal.aborted) return;
  isForbidden = !steps.ok && steps.failure.status === HttpStatus.Forbidden;
  failed.value = !steps.ok;
  if (steps.ok) attempts.value = steps.value;
});

watch(
  [
    client,
    () => props.runId,
    () => props.contentSourceId,
    () => props.pipelineId,
    () => session.pipelineState.value === ReadState.Loading,
    offset,
    () => props.canvas,
  ],
  ([api, runId, , pipelineId, arePipelinesLoading, , canvas], _, cancel) => {
    if (!api || !runId || (!pipelineId && arePipelinesLoading)) return;
    attempts.value = [];
    failed.value = false;
    void read.start();
    const timer = window.setInterval(
      () => {
        if (isForbidden || read.isReading || document.hidden) return;
        if (active.value || (run.value && failed.value)) void read.start();
      },
      canvas ? CanvasPollMs : PipelinePollMs,
    );
    cancel(() => {
      read.cancel();
      window.clearInterval(timer);
    });
  },
  { immediate: true },
);

useEventListener('visibilitychange', () => (isForbidden = false));

function outcome(value?: string) {
  if (!value) return 'Running';
  return value.replace(CamelCaseBoundary, '$1 $2').toLowerCase();
}

/** An attempt's outcome as a pill reads it: lowercase, `running` until it ends. */
function outcomeWords(value?: string) {
  return outcome(value).toLowerCase();
}

/** An attempt's pill tint: running, a clean fetch, a stop nobody needs to read, or one to look at. */
function outcomeTone(value?: string): InertPillVariant {
  if (!value) return InertPillVariant.Info;
  if (SuccessOutcome.test(value)) return InertPillVariant.Success;
  if (NeutralOutcome.test(value)) return InertPillVariant.Neutral;
  return InertPillVariant.Warning;
}

/** The figures under an attempt: its step, when it started and for how long, the answer, finds and the next try. */
function attemptFigures(row: RunAttemptModel) {
  return [
    { label: 'Step', value: row.step },
    { label: 'Duration', value: durationWords(row.startedAtUtc, row.finishedAtUtc) },
    { label: 'Response', value: row.httpStatus ? `HTTP ${row.httpStatus}` : undefined },
    { label: 'Found', value: row.discovered ? String(row.discovered) : undefined },
    { label: 'Retry after', value: row.retryAtUtc ? dateTimeOf(row.retryAtUtc) : undefined },
  ].filter((figure): figure is { label: string; value: string } => !!figure.value);
}

/** What an earlier attempt said, in one line: its answer and its message. */
function previousLine(row: RunAttemptModel) {
  return [row.httpStatus ? `HTTP ${row.httpStatus}` : undefined, row.message].filter(Boolean).join(' · ');
}

function attemptKey(row: RunAttemptModel) {
  return `${row.workItemId}:${row.attempt}`;
}

function targetLabel(target: string) {
  const href = webUrlOf(target);
  if (!href) return target;
  const url = new URL(href);
  const page = url.searchParams.get(PageQueryKey);
  if (page && WholeNumber.test(page)) return `Page ${page} · ${url.hostname}`;
  return url.pathname.split('/').filter(Boolean).at(-1) ?? url.hostname;
}

function movePage(delta: number) {
  selected.value = '';
  offset.value += delta * limit;
}
</script>

<template>
  <div class="grid min-w-0 gap-5">
    <BackLink
      v-if="!embedded"
      :to="{ kind: PlaceKind.Source, id: contentSourceId, tab: ContentSourceTab.Runs }"
      :label="`Runs of ${session.sourceName(contentSourceId)}`"
    />
    <p v-if="!client" class="text-sm text-muted-foreground" role="alert">The run audit could not be loaded.</p>
    <ReadFailure
      v-else-if="failed"
      :what="run ? 'Some run details' : 'The run audit'"
      :state="ReadState.Unavailable"
      :retry="read.start"
    />
    <p v-else-if="runId && !run" class="text-sm text-muted-foreground" role="status">Loading run…</p>
    <template v-if="run">
      <header class="grid min-w-0 gap-2">
        <div class="flex flex-wrap items-center gap-x-2.5 gap-y-1">
          <component
            :is="embedded ? 'h2' : 'h1'"
            :class="embedded ? 'text-lg font-semibold' : 'text-2xl font-semibold tracking-tight wrap-anywhere'"
          >
            {{ workLabelOf(run.type) }} run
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
      </header>
      <section v-if="client && !canvas" class="min-w-0" aria-label="Step attempts">
        <component
          :is="embedded ? 'div' : Card"
          v-bind="embedded ? {} : { padding: Padding.Xl }"
          class="@container grid min-w-0 gap-3"
        >
          <component :is="embedded ? 'h3' : 'h2'" class="text-lg font-semibold">Step attempts</component>
          <p v-if="!attempts.length && !failed" class="text-sm text-muted-foreground">
            {{ active ? 'Waiting for the worker.' : 'No recorded attempts on this page.' }}
          </p>
          <ul v-else-if="groups.length" class="grid min-w-0 divide-y divide-border">
            <li
              v-for="group in groups"
              :key="group.id"
              class="grid min-w-0 gap-2 py-3"
              v-bind="{ 'data-work-item': group.id }"
            >
              <div class="flex min-w-0 flex-wrap items-start justify-between gap-x-3 gap-y-2">
                <div class="grid min-w-0 flex-1 basis-48 gap-0.5">
                  <div class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1">
                    <span class="text-sm font-semibold wrap-anywhere">{{ targetLabel(group.final.target) }}</span>
                    <InertPill :variant="outcomeTone(group.final.outcomeType)">
                      {{ outcomeWords(group.final.outcomeType) }}
                    </InertPill>
                    <InertPill
                      v-if="group.previous.length"
                      :variant="InertPillVariant.Outline"
                      v-bind="{ 'data-final-attempt': '' }"
                    >
                      final attempt {{ group.final.attempt }}
                    </InertPill>
                  </div>
                  <a
                    v-if="webUrlOf(group.final.target)"
                    :href="webUrlOf(group.final.target)"
                    target="_blank"
                    rel="noopener noreferrer"
                    class="w-fit rounded-sm text-xs wrap-anywhere text-muted-foreground hover:text-foreground hover:underline"
                    :class="FocusRing.Default"
                  >
                    {{ group.final.target }}
                  </a>
                  <span
                    v-else-if="group.final.target !== targetLabel(group.final.target)"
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
                  Inspect steps
                </Button>
              </div>
              <dl class="flex flex-wrap gap-x-5 gap-y-1 text-xs">
                <div class="flex gap-1.5">
                  <dt class="text-muted-foreground">Started</dt>
                  <dd class="font-semibold tabular-nums">
                    <time :datetime="group.final.startedAtUtc" :title="agoOf(group.final.startedAtUtc)">
                      {{ dateTimeOf(group.final.startedAtUtc) }}
                    </time>
                  </dd>
                </div>
                <div v-for="figure in attemptFigures(group.final)" :key="figure.label" class="flex min-w-0 gap-1.5">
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
                  :class="FocusRing.Default"
                >
                  Previous attempts · {{ group.previous.length }}
                </summary>
                <ul class="mt-2 grid gap-1.5">
                  <li
                    v-for="earlier in group.previous"
                    :key="attemptKey(earlier)"
                    class="grid min-w-0 gap-x-3 gap-y-1 rounded-lg border border-border px-3 py-2 @xl:grid-cols-[auto_auto_minmax(0,1fr)_auto] @xl:items-center"
                    v-bind="{ 'data-attempt': earlier.attempt }"
                  >
                    <span class="font-medium whitespace-nowrap tabular-nums">
                      #{{ earlier.attempt }} ·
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
                        :aria-label="`Inspect the steps of attempt ${earlier.attempt}`"
                        @click="selected = attemptKey(earlier)"
                      >
                        Inspect steps
                      </Button>
                    </span>
                  </li>
                </ul>
              </details>
            </li>
          </ul>
          <div v-if="offset || attempts.length === limit" class="flex gap-2">
            <Button :size="Size.Sm" :variant="ButtonVariant.Outline" :is-disabled="offset === 0" @click="movePage(-1)">
              Previous
            </Button>
            <Button
              :size="Size.Sm"
              :variant="ButtonVariant.Outline"
              :is-disabled="attempts.length < limit"
              @click="movePage(1)"
            >
              Next
            </Button>
          </div>
        </component>
      </section>
    </template>
    <section
      v-if="canvas || operations.length"
      class="min-w-0"
      :aria-label="canvas ? 'Pipeline canvas' : 'Attempt operations'"
    >
      <component
        :is="embedded && !canvas ? 'div' : Card"
        v-bind="embedded && !canvas ? {} : { padding: Padding.Xl }"
        class="grid min-w-0 gap-3"
      >
        <div class="flex flex-wrap items-center justify-between gap-3">
          <component :is="embedded ? 'h3' : 'h2'" class="text-lg font-semibold">
            {{ canvas ? (planned ? 'Planned steps' : 'Pipeline steps') : 'Attempt operations' }}
          </component>
          <div v-if="canvas && attempts.length > 1" class="w-full min-w-0 sm:w-96">
            <ChoicePicker
              v-model="selected"
              :choices="attemptChoices"
              label="Attempt target"
              has-trigger-width
              is-searchable
            />
          </div>
        </div>
        <div v-if="attempt" class="grid min-w-0 gap-0.5 text-sm wrap-anywhere text-muted-foreground">
          <span>{{ attempt.target }} · attempt {{ attempt.attempt }} · {{ outcomeWords(attempt.outcomeType) }}</span>
          <span v-if="attempt.message">{{ attempt.message }}</span>
          <span v-if="attempt.retryAtUtc">Retry after {{ dateTimeOf(attempt.retryAtUtc) }}</span>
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
        <p v-else-if="attempt" class="text-sm text-muted-foreground">This attempt has an outcome record.</p>
        <p v-else class="text-sm text-muted-foreground">Waiting for the pipeline plan.</p>
        <div v-if="canvas && (offset || attempts.length === limit)" class="flex gap-2">
          <Button :size="Size.Sm" :variant="ButtonVariant.Outline" :is-disabled="offset === 0" @click="movePage(-1)">
            Newer attempts
          </Button>
          <Button
            :size="Size.Sm"
            :variant="ButtonVariant.Outline"
            :is-disabled="attempts.length < limit"
            @click="movePage(1)"
          >
            Older attempts
          </Button>
        </div>
      </component>
    </section>
  </div>
</template>
