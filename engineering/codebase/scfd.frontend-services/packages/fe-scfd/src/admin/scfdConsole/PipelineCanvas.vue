<script setup lang="ts">
import { computed, nextTick, ref, useTemplateRef, watch } from 'vue';
import { CalendarClock, History, Inbox, Settings2, X } from 'lucide-vue-next';
import { AiBrandMark } from '@wod-sdk-beta/fe/domain/aiBrands';
import { useMediaQuery } from '@wod-sdk-beta/fe/foundation/device';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { CoarseHitArea, FocusRing, Side, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { InertPill } from '@wod-sdk-beta/fe/presentation/display';
import { Drawer, DrawerContent, DrawerTitle } from '@wod-sdk-beta/fe/presentation/overlays';
import type { RunModel } from '../../contracts/EngineModels';
import type { PipelineStageKind, PipelineStageModel } from '../../contracts/PipelineStagesModel';
import { ScfdScopeConstants } from '../../contracts/ScfdScopeConstants';
import { FlowCanvas, FlowNodeKind } from '../../to-extract/presentation/display/flowCanvas';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import { activeRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import { isReadKnown } from './ConsoleRead';
import { dateTimeOf } from './DateWords';
import { modelOfStage, RunTones, runCounts, StageOrder, workLabelOf } from './PipelineActivity';
import { pipelineCanvasOf, triggerIdOf, type CanvasStage, type PipelineCanvasNode } from './PipelineCanvasPlan';
import { durationWords } from './PipelineSchedule';
import { CallModel } from './PipelineSteps';
import { PipelineTab } from './PipelineTab';
import { PipelineCanvasInspector } from './PipelineViews';
import { PlaceKind } from './PlaceKind';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { attemptChoicesOf, WholeRun } from './RunAttempts';
import RunPicker from './RunPicker.vue';
import { runProblem, statusWords } from './RunWords';
import { useScfdConsole } from './ScfdConsole';
import StopRunButton from './StopRunButton.vue';
import { useOpenedRuns } from './UseOpenedRuns';
import { RunAuditLimit, useRunAudit } from './UseRunAudit';

/** A pipeline's stages as lanes of live steps, or one stage as its own lane, with the details of the open node. */
defineOptions({ name: 'PipelineCanvas' });

const props = defineProps<{
  pipelineId: string;
  contentSourceId: string;
  /** The pipeline's name, for the canvas's own name. */
  label: string;
  stages: readonly PipelineStageModel[];
  /** How far the read of the stages has got. */
  state: ReadState;
  /** The pipeline's known runs, newest first, a run just queued among them. */
  runs: readonly RunModel[];
  /** The runs to show in place of the latest, one per stage at most. */
  openedRuns: readonly string[];
  /** The one stage to draw; every stage when absent. */
  stage?: PipelineStageKind | undefined;
  unavailableReason?: string | undefined;
  isPaused: boolean;
  isRefreshing: boolean;
  retry: () => unknown;
}>();
const emit = defineEmits<{
  updated: [run?: RunModel];
  /** Asks for other runs in place of the latest: the whole new list, empty to follow every latest one. */
  open: [ids: readonly string[]];
}>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().pipelines);

/** The window from which the details stand beside the canvas. @internal */
const BesideQuery = '(min-width: 1280px) and (min-height: 500px)';

/** The window too low to hold the page's head and a canvas. @internal */
const ShortQuery = '(max-height: 499px)';

const {
  runs: opened,
  isResolved: areRunsResolved,
  hasLost: hasLostRun,
  retry: retryOpened,
} = useOpenedRuns(() => ({
  ids: props.openedRuns,
  known: props.runs,
  pipelineId: props.pipelineId,
  stages: props.stage ? [props.stage] : StageOrder,
}));
const runsOf = (kind: PipelineStageKind) => props.runs.filter((run) => run.type === kind);
const openedOf = (kind: PipelineStageKind) => opened.value.find((run) => run.type === kind);

/** The run a stage's lane shows: the one the reader opened, else the one at work, else the latest. @internal */
function shownRun(kind: PipelineStageKind) {
  if (props.stage && props.stage !== kind) return undefined;
  const own = runsOf(kind);
  return openedOf(kind) ?? activeRun(own) ?? own[0];
}

/** Opens an earlier run of a stage beside those of the other stages; without one the stage's latest is followed. */
function openRun(kind: PipelineStageKind, id?: string) {
  const others = opened.value.filter((run) => run.type !== kind).map((run) => run.id);
  emit('open', id ? [...others, id] : others);
}

/** A run queued here is followed at once, also from a lane that showed an earlier one. */
function stageUpdated(run?: RunModel) {
  emit('updated', run);
  const own = StageOrder.find((kind) => kind === run?.type);
  if (own && openedOf(own)) openRun(own);
}

const canStop = computed(() => session.canOperate.value && session.can(ScfdScopeConstants.pipelinesRun));

/** One read per stage, idle without a run and once the run has ended. */
const audits = StageOrder.map((kind) => ({
  kind,
  ...useRunAudit(() => {
    const run = shownRun(kind);
    return {
      contentSourceId: props.contentSourceId,
      pipelineId: props.pipelineId,
      stage: kind,
      runId: run?.id,
      initialRun: run,
      isCanvas: true,
      hasTotals: true,
    };
  }),
}));
const auditOf = (kind: PipelineStageKind) => audits.find((audit) => audit.kind === kind)!;

const entries = computed<CanvasStage[]>(() =>
  props.stages
    .filter(({ type }) => !props.stage || type === props.stage)
    .map((stage) => {
      const { run, active, attempt, attempts, totals, isWhole } = auditOf(stage.type);
      return {
        stage,
        run: run.value,
        isActive: active.value,
        ...(isWhole.value ? { whole: { totals: totals.value, attempts: attempts.value } } : { attempt: attempt.value }),
      };
    }),
);
const entryOf = (kind: string) => entries.value.find(({ stage }) => stage.type === kind);

/** Whether the first attempts are in, so the flow is not drawn as a plan that fills up at once. */
const isReady = ref(false);
watch(
  () =>
    isReadKnown(props.state) &&
    areRunsResolved.value &&
    entries.value.every(({ stage }) => {
      const audit = auditOf(stage.type);
      return !shownRun(stage.type) || audit.isRead.value || audit.failed.value;
    }),
  (isKnown) => {
    if (isKnown) isReady.value = true;
  },
  { immediate: true },
);

const flow = computed(() =>
  pipelineCanvasOf(entries.value, { isUnavailable: !!props.unavailableReason, isPaused: props.isPaused }),
);
const name = computed(() => {
  const { pipelineSteps, stageSteps } = texts.value.canvas;
  return props.stage ? stageSteps(workLabelOf(props.stage)) : pipelineSteps(props.label);
});
const labels = computed(() => ({ ...texts.value.canvas.flow, states: texts.value.canvas.states }));
const words = computed(() => texts.value.canvas.details);
const failedAudits = computed(() => audits.filter((audit) => audit.failed.value));
const retrySteps = () => Promise.all(failedAudits.value.map((audit) => audit.retry()));

const canvas = useTemplateRef<{ reveal(id: string): void; focusNode(id: string): void }>('canvas');
const isBeside = useMediaQuery(BesideQuery);
const selectedId = ref<string>();
const selected = computed(() => flow.value.nodes.find((node) => node.id === selectedId.value));
const selectedEntry = computed(() => (selected.value ? entryOf(selected.value.stage) : undefined));
const hasDetailsBeside = computed(() => isBeside.value && !!selected.value && !!selectedEntry.value);
const detailsTitle = computed(() => {
  if (selected.value?.kind === FlowNodeKind.Trigger) return words.value.stage;
  return selected.value?.kind === FlowNodeKind.Store ? words.value.queue : words.value.step;
});

/** The canvas fills a phone held on its side, so it is what the page shows there. */
const isShort = useMediaQuery(ShortQuery);
const frame = useTemplateRef<HTMLElement>('frame');
watch([isShort, isReady], ([isNowShort]) => {
  if (isNowShort) requestAnimationFrame(() => frame.value?.scrollIntoView({ block: 'start' }));
});

// The details take room from the canvas, so the open node may stand outside it after the new layout.
// Both are getters: a shallow ref among the sources would run this on every update and pull a moved view back.
watch([() => selected.value?.id, () => isBeside.value], async ([id, hasRoom]) => {
  if (!id || !hasRoom) return;
  await nextTick();
  requestAnimationFrame(() => canvas.value?.reveal(id));
});

function close() {
  const id = selectedId.value;
  selectedId.value = undefined;
  if (id) void nextTick(() => canvas.value?.focusNode(id));
}

/** The facts of a lane's run in one line; what stopped a run that did not get through comes first. */
function laneFacts({ stage, run }: CanvasStage) {
  if (!stage.operationKeys?.length) return texts.value.canvas.noSteps;
  if (!run) return texts.value.canvas.noRuns;
  const problem = run.isAttentionNeeded ? runProblem(run) : undefined;
  return [
    problem && (problem.sentence || problem.label),
    dateTimeOf(run.startedAtUtc ?? run.queuedAtUtc),
    durationWords(run.startedAtUtc, run.finishedAtUtc),
    runCounts(run),
  ]
    .filter(Boolean)
    .join(' · ');
}

/** The model whose mark stands on a node. */
function brandOf(node: PipelineCanvasNode) {
  return node.step?.key === CallModel ? modelOfStage(entryOf(node.stage)?.stage) : undefined;
}

/** Whether a stage has another run to open, or one that is open. */
const hasRunChoice = (kind: PipelineStageKind) => runsOf(kind).length > 1 || !!openedOf(kind);

/** The attempts of the one stage on screen. */
const own = computed(() => (props.stage ? auditOf(props.stage) : undefined));
const hasTotals = computed(() => !!own.value?.totals.value.length);
const choices = computed(() => attemptChoicesOf(own.value?.attempts.value ?? [], hasTotals.value));
const hasOlder = computed(() => own.value?.attempts.value.length === RunAuditLimit);
const hasAttemptBar = computed(() => (own.value?.attempts.value.length ?? 0) > 1 || !!own.value?.offset.value);
const chosen = computed({
  get: () => {
    const key = own.value?.selected.value ?? '';
    return key === WholeRun && !hasTotals.value ? '' : key;
  },
  set: (key) => {
    if (own.value) own.value.selected.value = key;
  },
});
</script>

<template>
  <section class="relative grid min-w-0 gap-3" :aria-label="name" v-bind="{ 'data-pipeline-canvas': stage ?? 'all' }">
    <!-- Over the canvas, whose one lane leaves the top free; a low window has no room for that, so there it is a row. -->
    <div
      v-if="hasAttemptBar || (stage && hasRunChoice(stage))"
      class="absolute top-3 left-3 z-10 flex flex-wrap items-center gap-2 [@media(max-height:499px)]:static"
      :class="hasDetailsBeside ? 'max-w-[calc(100%-24.5rem)]' : 'max-w-[calc(100%-1.5rem)]'"
      v-bind="{ 'data-attempt-bar': '' }"
    >
      <div v-if="stage && hasRunChoice(stage)" class="w-72 max-w-full min-w-0 rounded-lg bg-card">
        <RunPicker
          :runs="runsOf(stage)"
          :opened="openedOf(stage)"
          :label="texts.canvasRuns.run"
          @open="openRun(stage, $event)"
        />
      </div>
      <div v-if="own && own.attempts.value.length > 1" class="w-72 max-w-full min-w-0 rounded-lg bg-card">
        <ChoicePicker
          v-model="chosen"
          :choices="choices"
          :label="texts.canvas.attempt"
          has-trigger-width
          is-searchable
        />
      </div>
      <div v-if="own && (own.offset.value || hasOlder)" class="flex gap-2">
        <Button
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="!own.offset.value"
          @click="own.movePage(-1)"
        >
          {{ texts.canvas.newerAttempts }}
        </Button>
        <Button :size="Size.Sm" :variant="ButtonVariant.Outline" :is-disabled="!hasOlder" @click="own.movePage(1)">
          {{ texts.canvas.olderAttempts }}
        </Button>
      </div>
    </div>
    <div
      ref="frame"
      class="flex h-[calc(100dvh-17rem)] min-h-104 min-w-0 scroll-mt-16 gap-4 [@media(max-height:499px)]:h-[calc(100dvh-8.5rem)] [@media(max-height:499px)]:min-h-56"
    >
      <div class="relative min-w-0 flex-1">
        <FlowCanvas
          v-if="isReady && flow.nodes.length"
          ref="canvas"
          v-model:selected-id="selectedId"
          class="h-full"
          :lanes="flow.lanes"
          :nodes="flow.nodes"
          :edges="flow.edges"
          :label="name"
          :labels="labels"
          :start-id="opened[0] && triggerIdOf(opened[0].type as PipelineStageKind)"
        >
          <template #icon="{ node }">
            <AiBrandMark v-if="brandOf(node)" :model="brandOf(node)!" :size="28" v-bind="{ 'data-step-brand': '' }" />
            <Icon v-else-if="node.step" :icon="node.step.icon" :size="28" :class="node.step.color" />
            <Icon v-else :icon="node.kind === FlowNodeKind.Store ? Inbox : CalendarClock" :size="28" />
          </template>
          <template #lane="{ lane }">
            <div v-if="entryOf(lane.id)" class="flex min-w-0 items-center gap-2.5">
              <ConsoleLink
                v-if="!stage"
                :to="{
                  kind: PlaceKind.Pipeline,
                  id: pipelineId,
                  stage: entryOf(lane.id)!.stage.type,
                  tab: PipelineTab.Canvas,
                  canvasRuns: opened.filter((run) => run.type === lane.id).map((run) => run.id),
                }"
                class="shrink-0 rounded-sm text-sm font-semibold text-primary underline-offset-4 hover:underline"
                :class="['relative', CoarseHitArea.After, FocusRing.Default]"
                v-bind="{ 'aria-label': texts.canvas.openStage(lane.label) }"
              >
                {{ lane.label }}
              </ConsoleLink>
              <span v-else class="shrink-0 text-sm font-semibold">{{ lane.label }}</span>
              <InertPill v-if="entryOf(lane.id)!.run" :variant="RunTones[entryOf(lane.id)!.run!.status]">
                {{ statusWords(entryOf(lane.id)!.run!.status) }}
              </InertPill>
              <div v-if="!stage && hasRunChoice(entryOf(lane.id)!.stage.type)" class="flex min-w-0">
                <RunPicker
                  :runs="runsOf(entryOf(lane.id)!.stage.type)"
                  :opened="openedOf(entryOf(lane.id)!.stage.type)"
                  :label="texts.canvasRuns.runOf(lane.label)"
                  is-inline
                  @open="openRun(entryOf(lane.id)!.stage.type, $event)"
                >
                  <Icon v-if="openedOf(entryOf(lane.id)!.stage.type)" :icon="History" :size="14" class="shrink-0" />
                  <span class="min-w-0 truncate">{{ laneFacts(entryOf(lane.id)!) }}</span>
                </RunPicker>
              </div>
              <span
                v-else
                class="min-w-0 truncate text-xs text-muted-foreground tabular-nums"
                :title="laneFacts(entryOf(lane.id)!)"
              >
                {{ laneFacts(entryOf(lane.id)!) }}
              </span>
              <button
                type="button"
                class="grid size-7 shrink-0 cursor-pointer place-items-center rounded-lg bg-card text-muted-foreground hover:bg-muted hover:text-foreground"
                :class="['relative', CoarseHitArea.After, FocusRing.Default]"
                :aria-label="texts.canvas.stageSettings(lane.label)"
                @click="selectedId = triggerIdOf(entryOf(lane.id)!.stage.type)"
              >
                <Icon :icon="Settings2" :size="16" />
              </button>
              <StopRunButton
                v-if="canStop && entryOf(lane.id)!.isActive"
                :run="entryOf(lane.id)!.run!"
                is-compact
                @stopped="emit('updated')"
              />
            </div>
          </template>
        </FlowCanvas>
        <div
          v-else
          class="grid h-full place-items-center rounded-xl border border-border bg-background p-6 text-sm text-muted-foreground"
        >
          <ReadFailure v-if="state === ReadState.Unavailable" :what="texts.read.stages" :state="state" :retry="retry" />
          <p v-else-if="isReady || state === ReadState.Missing">{{ texts.canvas.noStages }}</p>
          <p v-else role="status">{{ texts.canvas.loading }}</p>
        </div>
        <!-- Over the canvas, so a failed read moves nothing. -->
        <div
          v-if="isReady && (state === ReadState.Stale || failedAudits.length || hasLostRun)"
          class="absolute bottom-3 left-3 grid w-fit max-w-[calc(100%-1.5rem)] gap-2 rounded-xl border border-border bg-card px-3 py-2 shadow-md"
          v-bind="{ 'data-canvas-notice': '' }"
        >
          <ReadFailure v-if="state === ReadState.Stale" :what="texts.read.stages" :state="state" :retry="retry" />
          <ReadFailure
            v-if="failedAudits.length"
            :what="texts.read.stepDetails"
            :state="ReadState.Unavailable"
            :retry="retrySteps"
          />
          <div v-if="hasLostRun" class="flex flex-wrap items-center gap-2">
            <ReadFailure :what="texts.canvasRuns.linked" :state="ReadState.Unavailable" :retry="retryOpened" />
            <Button
              :size="Size.Sm"
              :variant="ButtonVariant.Ghost"
              @click="
                emit(
                  'open',
                  opened.map((run) => run.id),
                )
              "
            >
              {{ texts.canvasRuns.followLatest }}
            </Button>
          </div>
        </div>
      </div>
      <aside
        v-if="hasDetailsBeside && selected && selectedEntry"
        class="flex w-88 shrink-0 flex-col gap-2 overflow-y-auto"
        :aria-label="detailsTitle"
        v-bind="{ 'data-canvas-details': 'beside' }"
        @keydown.esc="close"
      >
        <div class="flex items-center justify-between gap-2 ps-1">
          <span class="text-sm font-medium text-muted-foreground">{{ detailsTitle }}</span>
          <Button :size="Size.Sm" :variant="ButtonVariant.Ghost" :aria-label="words.close" @click="close">
            <Icon :icon="X" :size="16" />
          </Button>
        </div>
        <PipelineCanvasInspector
          :node="selected"
          :entry="selectedEntry"
          :pipeline-id="pipelineId"
          :unavailable-reason="unavailableReason"
          :is-refreshing="isRefreshing"
          :has-stage-link="!stage"
          @updated="stageUpdated"
        />
      </aside>
    </div>
    <Drawer v-if="!isBeside" :open="!!selected" :side="Side.Right" @update:open="$event || close()">
      <DrawerContent size="sm" class="overflow-y-auto" v-bind="{ 'data-canvas-details': 'sheet' }">
        <div class="flex items-center justify-between gap-2 pb-2 ps-1">
          <DrawerTitle class="text-sm font-medium text-muted-foreground">{{ detailsTitle }}</DrawerTitle>
          <Button :size="Size.Sm" :variant="ButtonVariant.Ghost" :aria-label="words.close" @click="close">
            <Icon :icon="X" :size="16" />
          </Button>
        </div>
        <PipelineCanvasInspector
          v-if="selected && selectedEntry"
          :node="selected"
          :entry="selectedEntry"
          :pipeline-id="pipelineId"
          :unavailable-reason="unavailableReason"
          :is-refreshing="isRefreshing"
          :has-stage-link="!stage"
          @updated="stageUpdated"
        />
      </DrawerContent>
    </Drawer>
  </section>
</template>
