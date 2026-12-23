<script setup lang="ts">
import { computed, ref, shallowRef, watch } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type RunModel,
  PipelinePauseReasonType,
  PipelineStageKind,
  PipelineStatus,
  PlatformInstanceType,
  WorkType,
} from '../../contracts';

import { ScfdScopeConstants } from '../../contracts/ScfdScopeConstants';
import BackLink from './BackLink.vue';
import ChoicePicker from './ChoicePicker.vue';
import ConsoleLink from './ConsoleLink.vue';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import ContentSourceStatePill from './ContentSourceStatePill.vue';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import { useScfdConsole } from './ScfdConsole';

import { activeRun } from './ConsoleFormat';
import { inStageOrder, RunTones, WorkInitials, WorkLabels } from './PipelineActivity';

import { autoOffWords } from './PipelineSchedule';

import PipelineDiscoveries from './PipelineDiscoveries.vue';
import PipelineStageCard from './PipelineStageCard.vue';
import RunAuditPanel from './RunAuditPanel.vue';
import RunFacts from './RunFacts.vue';
import ContentSourcePipelinesTab from './ContentSourcePipelinesTab.vue';
import { statusWords } from './ContentSourceWords';
import { CoarseHitArea, Padding, Size, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { usePipelineStages } from './UsePipelineStages';

import { PipelineTab } from './PipelineTab';

import { ReadState } from './ReadState';

import { PlaceKind } from './PlaceKind';

import { ContentSourceTab } from './ContentSourceTab';

/** The run filter that keeps every stage's runs. @internal */
const AllStages = 'all';

const props = defineProps<{ pipelineId: string; stage?: PipelineStageKind; runId?: string; tab?: PipelineTab }>();
const session = useScfdConsole();
const canRead = computed(() => session.can(ScfdScopeConstants.pipelinesRead));
const pipeline = computed(() => (canRead.value ? session.pipelineOf(props.pipelineId) : undefined));
const source = computed(() => (pipeline.value ? session.overviewOf(pipeline.value.contentSourceId) : undefined));
const unavailableReason = computed(() => contentSourceUnavailableReason(source.value));
const isInstagram = computed(() => {
  const contentSourceId = pipeline.value?.contentSourceId;
  return (
    !!contentSourceId &&
    (source.value?.platformInstanceType ?? session.contentSourceOf(contentSourceId)?.platformInstanceType) ===
      PlatformInstanceType.Instagram
  );
});
const stage = computed(() => (isInstagram.value ? undefined : props.stage));
const autoOff = computed(() => (pipeline.value?.autoOff ? autoOffWords(pipeline.value.autoOff) : undefined));
const {
  stages,
  state: stageState,
  isRefreshing,
  refresh,
} = usePipelineStages(() => (isInstagram.value ? '' : (pipeline.value?.id ?? '')));
const { pipelineState } = session;
const kind = ref<WorkType | typeof AllStages>(AllStages);
const submitted = shallowRef<RunModel>();
const isUpdatingPipeline = ref(false);
const tab = computed(() => {
  if (props.runId) return PipelineTab.Logs;
  return isInstagram.value && props.tab === PipelineTab.Discoveries
    ? PipelineTab.Overview
    : (props.tab ?? PipelineTab.Overview);
});
const place = computed(() => ({
  kind: PlaceKind.Pipeline,
  id: props.pipelineId,
  ...(stage.value ? { stage: stage.value } : {}),
}));
const allTabs = [
  { id: PipelineTab.Overview, label: 'Overview' },
  { id: PipelineTab.Logs, label: 'Logs' },
  { id: PipelineTab.Discoveries, label: 'Discoveries' },
] as const;
const tabs = computed(() => (isInstagram.value ? allTabs.filter(({ id }) => id !== PipelineTab.Discoveries) : allTabs));
const canPause = computed(
  () =>
    session.canOperate.value &&
    session.can(ScfdScopeConstants.pipelinesManage) &&
    (pipeline.value?.status === PipelineStatus.Active ||
      pipeline.value?.pauseReasonType === PipelinePauseReasonType.Operator),
);

const knownRuns = computed(() => {
  const byId = new Map(session.runsOf(props.pipelineId).map((run) => [run.id, run]));
  for (const stage of stages.value) {
    for (const run of stage.runs) byId.set(run.id, run);
  }
  return byId;
});

watch(knownRuns, (rows) => {
  if (submitted.value && rows.has(submitted.value.id)) submitted.value = undefined;
});

const recent = computed(() => {
  const rows = [...knownRuns.value.values()];
  if (submitted.value && !knownRuns.value.has(submitted.value.id)) rows.push(submitted.value);
  return rows.sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || b.id.localeCompare(a.id));
});
const kinds = computed(() => [
  ...new Set([...stages.value.map((stage) => stage.type), ...recent.value.map((run) => run.type)]),
]);
const historyChoices = computed(() => [
  { value: AllStages, label: 'All stages' },
  ...kinds.value.map((value) => ({ value, label: workLabel(value) })),
]);
const filter = computed(() => stage.value ?? (tab.value === PipelineTab.Logs ? kind.value : AllStages));
const history = computed(() => recent.value.filter((run) => filter.value === AllStages || run.type === filter.value));
const current = computed(() => activeRun(history.value));
const selectedId = computed(() => props.runId ?? current.value?.id ?? history.value[0]?.id);
const selectedRun = computed(() => recent.value.find((run) => run.id === selectedId.value));
const selectedStage = computed(() => stages.value.find((item) => item.type === stage.value));
const orderedStages = computed(() => inStageOrder(stages.value));
/** Whether the session's own read of this pipeline's runs answered: until it does, an empty history proves nothing. */
const runState = computed(() => session.runStateOf(props.pipelineId));
/** What an empty run list says: still reading, unreadable, or truly none. */
const noRunsWords = computed(() => {
  if (runState.value === ReadState.Loading || stageState.value === ReadState.Loading) return 'Loading runs…';
  if (runState.value === ReadState.Unavailable) return 'No run could be loaded.';
  return filter.value === AllStages ? 'No runs yet.' : 'No runs for this pipeline yet.';
});

/** The model a run's stage calls, for the canvas's model step; only Post Content Processing calls one. */
function modelOf(kind?: WorkType) {
  const row = stages.value.find((item) => item.type === kind);
  return row?.type === PipelineStageKind.PostContentProcessing ? row.options.model?.trim() || undefined : undefined;
}

async function retryRuns() {
  await Promise.all([session.retryRuns([props.pipelineId]), refresh()]);
}

function workLabel(kind: WorkType) {
  return kind === WorkType.Capture && isInstagram.value ? 'Capture' : WorkLabels[kind];
}

/** Keeps a queued run in view and reads the stages again; the session's write already read the pool. */
function stageUpdated(run?: RunModel) {
  if (run) submitted.value = run;
  void refresh();
}

async function togglePipeline() {
  const row = pipeline.value;
  if (!row || !canPause.value || isUpdatingPipeline.value) return;
  isUpdatingPipeline.value = true;
  try {
    await session.setPipelinePaused(row.id, row.status === PipelineStatus.Active);
    void refresh();
  } finally {
    isUpdatingPipeline.value = false;
  }
}
</script>

<template>
  <div v-if="pipeline" class="@container grid min-w-0 gap-5">
    <BackLink
      :to="
        stage
          ? { kind: PlaceKind.Pipeline, id: pipeline.id }
          : { kind: PlaceKind.Source, id: pipeline.contentSourceId, tab: ContentSourceTab.Pipelines }
      "
      :label="stage ? session.pipelineLabel(pipeline) : session.sourceName(pipeline.contentSourceId)"
    />
    <header class="flex flex-wrap items-start justify-between gap-4">
      <div class="flex min-w-0 grow basis-64 flex-col gap-2">
        <h1 class="text-2xl font-semibold tracking-tight wrap-anywhere">
          {{ stage ? `${WorkLabels[stage]} pipeline` : session.pipelineLabel(pipeline) }}
        </h1>
        <p v-if="autoOff && pipeline.autoOff" class="text-sm text-muted-foreground" v-bind="{ 'data-auto-off': '' }">
          {{ autoOff.detail }} ·
          <ConsoleLink
            :to="{ kind: PlaceKind.Pipeline, id: pipeline.id, run: pipeline.autoOff.runId }"
            class="rounded-sm font-medium text-primary underline-offset-4 hover:underline"
            :class="['relative', CoarseHitArea.After, FocusRing.Default]"
            v-bind="{ 'aria-label': 'Open the run that turned the schedules off' }"
          >
            the run
          </ConsoleLink>
        </p>
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <ContentSourceStatePill v-if="source && unavailableReason" :source="source" />
        <InertPill v-if="pipeline.status !== PipelineStatus.Active" :variant="InertPillVariant.Warning">
          {{ pipeline.status.toLowerCase() }}
        </InertPill>
        <InertPill v-if="autoOff" :variant="InertPillVariant.Warning">
          {{ autoOff.words }}
        </InertPill>
        <Button
          v-if="!stage && canPause"
          :size="Size.Sm"
          :variant="ButtonVariant.Outline"
          :is-disabled="isUpdatingPipeline || session.pending.value"
          @click="togglePipeline"
        >
          {{ pipeline.status === PipelineStatus.Active ? 'Pause pipeline' : 'Resume pipeline' }}
        </Button>
        <a
          v-if="selectedStage?.catalog?.url.startsWith('https://')"
          :href="selectedStage.catalog.url"
          target="_blank"
          rel="noopener noreferrer"
          class="text-sm font-medium text-primary hover:underline"
          :class="['relative', CoarseHitArea.After]"
        >
          {{ selectedStage.catalog.label }} ↗
        </a>
      </div>
    </header>
    <nav aria-label="Pipeline views" class="flex gap-1 border-b border-border">
      <ConsoleLink
        v-for="view in tabs"
        :key="view.id"
        :to="{ ...place, tab: view.id }"
        v-bind="{ 'aria-current': tab === view.id ? 'page' : undefined }"
        class="border-b-2 px-3 py-2.5 text-sm font-medium transition sm:px-4"
        :class="
          tab === view.id
            ? 'border-primary text-foreground'
            : 'border-transparent text-muted-foreground hover:text-foreground'
        "
      >
        {{ view.label }}
      </ConsoleLink>
    </nav>
    <template v-if="tab === PipelineTab.Overview && isInstagram">
      <ContentSourcePipelinesTab v-if="source" :source="source" :profile-pipeline-id="pipeline.id" />
      <p v-else role="status" class="text-sm text-muted-foreground">Source details are unavailable.</p>
    </template>
    <template v-else-if="tab === PipelineTab.Overview">
      <ReadFailure what="The stages" :state="stageState" :retry="refresh" />
      <p v-if="stageState === ReadState.Loading" role="status" class="text-sm text-muted-foreground">
        Loading pipelines…
      </p>
      <!-- Wide: the run and its canvas in the main column beside the stage card. Narrow: the stage card first. -->
      <div v-if="selectedStage" class="grid min-w-0 items-start gap-5 @5xl:grid-cols-[minmax(0,1fr)_22rem]">
        <aside aria-label="Stage" class="min-w-0 @5xl:col-start-2 @5xl:row-start-1">
          <PipelineStageCard
            :stage="selectedStage"
            :pipeline-id="pipeline.id"
            :show-detail-link="false"
            :unavailable-reason="unavailableReason"
            :is-refreshing="isRefreshing"
            @updated="stageUpdated"
          />
        </aside>
        <div class="@container/main min-w-0 @5xl:col-start-1 @5xl:row-start-1">
          <RunAuditPanel
            :key="selectedId ?? selectedStage.type"
            :content-source-id="pipeline.contentSourceId"
            :pipeline-id="pipeline.id"
            :stage="selectedStage.type"
            :operation-keys="selectedStage.operationKeys ?? []"
            v-bind="{
              ...(selectedId ? { runId: selectedId } : {}),
              ...(selectedRun ? { initialRun: selectedRun } : {}),
              ...(modelOf(selectedStage.type) ? { model: modelOf(selectedStage.type) } : {}),
            }"
            canvas
            embedded
          />
        </div>
      </div>
      <p
        v-else-if="stage && (isReadKnown(stageState) || stageState === ReadState.Missing)"
        class="text-sm text-muted-foreground"
      >
        This pipeline is unavailable.
      </p>
      <section v-else-if="!stage" class="grid min-w-0 gap-5 @4xl:grid-cols-3" aria-label="Section pipelines">
        <PipelineStageCard
          v-for="entry in orderedStages"
          :key="entry.type"
          :stage="entry"
          :pipeline-id="pipeline.id"
          :unavailable-reason="unavailableReason"
          :is-refreshing="isRefreshing"
          @updated="stageUpdated"
        />
      </section>
    </template>
    <div
      v-else-if="tab === PipelineTab.Logs"
      class="grid min-w-0 items-start gap-5 @5xl:grid-cols-[minmax(0,1fr)_22rem]"
    >
      <section class="min-w-0" aria-label="Run monitor">
        <Card :padding="Padding.Xl" class="grid min-w-0 gap-4">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <h2 class="font-semibold">{{ runId ? 'Selected run' : current ? 'Current run' : 'Latest run' }}</h2>
            <ConsoleLink
              v-if="runId"
              :to="{ ...place, tab: PipelineTab.Logs }"
              class="text-sm font-medium text-primary hover:underline"
              :class="['relative', CoarseHitArea.After]"
            >
              Follow live
            </ConsoleLink>
            <InertPill v-else :variant="InertPillVariant.Outline">following live</InertPill>
          </div>
          <RunAuditPanel
            v-if="selectedId"
            :key="selectedId"
            :run-id="selectedId"
            :content-source-id="pipeline.contentSourceId"
            :pipeline-id="pipeline.id"
            v-bind="{
              ...(selectedRun ? { initialRun: selectedRun } : {}),
              ...(stage ? { stage } : {}),
              ...(modelOf(selectedRun?.type) ? { model: modelOf(selectedRun?.type) } : {}),
            }"
            embedded
          />
          <p v-else class="text-sm text-muted-foreground" role="status">{{ noRunsWords }}</p>
        </Card>
      </section>
      <section class="min-w-0" aria-label="Run history">
        <Card :padding="Padding.Xl" class="grid min-w-0 gap-3">
          <div class="flex flex-wrap items-center justify-between gap-2">
            <div class="flex flex-wrap items-center gap-2">
              <h2 class="font-semibold">Run history</h2>
              <InertPill
                v-if="runState === ReadState.Stale"
                :variant="InertPillVariant.Warning"
                v-bind="{ 'data-runs-stale': '' }"
              >
                stale
              </InertPill>
            </div>
            <div v-if="!stage && kinds.length" class="w-36">
              <ChoicePicker v-model="kind" :choices="historyChoices" label="Filter history by stage" />
            </div>
          </div>
          <ReadFailure what="The runs" :state="runState" :retry="retryRuns" v-bind="{ 'data-runs-failed': '' }" />
          <p
            v-if="!history.length && (runState === ReadState.Loading || stageState === ReadState.Loading)"
            class="text-sm text-muted-foreground"
            role="status"
          >
            Loading runs…
          </p>
          <p v-else-if="!history.length && runState !== ReadState.Unavailable" class="text-sm text-muted-foreground">
            No matching runs.
          </p>
          <ul v-else-if="history.length" class="max-h-96 divide-y divide-border overflow-y-auto">
            <li v-for="run in history" :key="run.id">
              <ConsoleLink
                :to="{ ...place, run: run.id }"
                v-bind="{ 'aria-current': run.id === selectedId ? 'true' : undefined }"
                class="grid gap-1 rounded-lg px-3 py-2.5 hover:bg-muted/50"
                :class="[{ 'bg-primary/10': run.id === selectedId }, FocusRing.Flush]"
              >
                <div class="flex flex-wrap items-center justify-between gap-1.5">
                  <Tooltip :content="workLabel(run.type)" :open-delay="200">
                    <span class="text-sm font-medium" v-bind="{ 'data-run-stage': run.type }">
                      <template v-if="WorkInitials[run.type]">
                        <span aria-hidden="true">{{ WorkInitials[run.type] }}</span>
                        <span class="sr-only">{{ workLabel(run.type) }}</span>
                      </template>
                      <template v-else>{{ workLabel(run.type) }}</template>
                    </span>
                  </Tooltip>
                  <InertPill :variant="RunTones[run.status]">
                    {{ statusWords(run.status) }}
                  </InertPill>
                </div>
                <RunFacts :run="run" compact />
              </ConsoleLink>
            </li>
          </ul>
        </Card>
      </section>
    </div>
    <PipelineDiscoveries v-else :pipeline-id="pipeline.id" :content-source-id="pipeline.contentSourceId" />
  </div>
  <section v-else class="grid gap-3" aria-label="Pipeline">
    <BackLink
      v-if="canRead && pipelineState !== ReadState.Loading"
      :to="{ kind: PlaceKind.Pipelines }"
      label="Pipelines"
    />
    <h1 class="text-2xl font-semibold">Pipeline</h1>
    <p v-if="!canRead" class="text-sm text-muted-foreground">This session cannot read pipelines.</p>
    <p v-else-if="pipelineState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
      Loading pipeline…
    </p>
    <template v-else>
      <p v-if="isReadKnown(pipelineState)" class="text-sm text-muted-foreground">
        This pipeline was not found in the open workspace.
      </p>
      <ReadFailure what="The pipelines" :state="pipelineState" :retry="session.refresh" />
    </template>
  </section>
</template>
