<script setup lang="ts">
import { computed, ref, shallowRef, watch } from 'vue';
import { DeviceClass } from '@wod-sdk-beta/fe/foundation/device';
import { CoarseHitArea, FocusRing, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import {
  type PipelineStageKind,
  type RunModel,
  PipelinePauseReasonType,
  PipelineStatus,
  PlatformInstanceType,
  ScfdScopeConstants,
} from '../../contracts';
import {
  GateOrientation,
  OrientationGate,
  readGateDevice,
} from '../../to-extract/presentation/feedback/orientationGate';
import BackLink from './BackLink.vue';
import { wordsOfCode } from './CodeWords';
import { consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import { isReadKnown } from './ConsoleRead';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import ContentSourceStatePill from './ContentSourceStatePill.vue';
import { ContentSourceTab } from './ContentSourceTab';
import { ContentSourcePipelinesTab, ContentSourceViewLoaders } from './ContentSourceViews';
import { useViewLoaders } from './LazyView';
import { workLabelOf } from './PipelineActivity';
import { autoOffWords } from './PipelineSchedule';
import { PipelineTab } from './PipelineTab';
import {
  loadCanvasDetails,
  PipelineCanvas,
  PipelineDiscoveries,
  PipelineLogs,
  PipelineOverview,
  PipelineViewLoaders,
} from './PipelineViews';
import { PlaceKind } from './PlaceKind';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';
import { usePipelineStages } from './UsePipelineStages';

/** The views an Instagram pipeline lacks: it reads no stages and keeps no discoveries. @internal */
const StageTabs: readonly PipelineTab[] = [PipelineTab.Canvas, PipelineTab.Discoveries];

/** One pipeline, or one of its stages, on its own page: the header over its Canvas, Overview, Logs and Discoveries. */
defineOptions({ name: 'PipelinePanel' });

const props = defineProps<{
  pipelineId: string;
  stage?: PipelineStageKind;
  /** The run whose log is shown. */
  runId?: string;
  tab?: PipelineTab;
  /** The runs the canvas shows in place of the latest, one per stage at most. */
  canvasRuns?: readonly string[];
}>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().pipelines);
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
const isUpdatingPipeline = ref(false);
/** The view of an address that names none; a phone starts on the one that works upright. */
const firstTab = readGateDevice() === DeviceClass.Phone ? PipelineTab.Overview : PipelineTab.Canvas;
const tab = computed(() => {
  if (props.runId) return PipelineTab.Logs;
  const asked = props.tab ?? (props.canvasRuns?.length ? PipelineTab.Canvas : firstTab);
  return isInstagram.value && StageTabs.includes(asked) ? PipelineTab.Overview : asked;
});
/** A stage's canvas goes back to its pipeline's canvas, also on a phone, whose first view is another. */
const canvasTab = computed(() => (props.tab === PipelineTab.Canvas ? { tab: PipelineTab.Canvas } : {}));
const place = computed(() => ({
  kind: PlaceKind.Pipeline,
  id: props.pipelineId,
  ...(stage.value ? { stage: stage.value } : {}),
}));
/** The runs chosen on the canvas while the host app gives it no address to keep them in. */
const chosenRuns = ref<readonly string[]>([]);
const openedRuns = computed(() => (session.navigation.value ? (props.canvasRuns ?? []) : chosenRuns.value));

/** Opens runs on the canvas as a step of the browser's history; the same address keeps the canvas as it stands. */
function openRuns(ids: readonly string[]) {
  chosenRuns.value = ids;
  const named = props.tab ?? (firstTab === PipelineTab.Canvas ? undefined : PipelineTab.Canvas);
  session.navigation.value?.go({ ...place.value, ...(named ? { tab: named } : {}), canvasRuns: ids });
}
const tabs = computed(() =>
  Object.values(PipelineTab)
    .filter((id) => !isInstagram.value || !StageTabs.includes(id))
    .map((id) => ({ id, label: texts.value.page.tabs[id] })),
);
/** Loads a view's code; an Instagram pipeline's Overview is its source's Pipelines tab. */
const loaderOf = (id: PipelineTab) =>
  isInstagram.value && id === PipelineTab.Overview ? ContentSourceViewLoaders.pipelines : PipelineViewLoaders[id];
useViewLoaders(loaderOf(tab.value), () => [
  ...tabs.value.map(({ id }) => loaderOf(id)),
  ...(isInstagram.value ? [] : [loadCanvasDetails]),
]);

const canPause = computed(
  () =>
    session.canOperate.value &&
    session.can(ScfdScopeConstants.pipelinesManage) &&
    (pipeline.value?.status === PipelineStatus.Active ||
      pipeline.value?.pauseReasonType === PipelinePauseReasonType.Operator),
);

const knownRuns = computed(() => {
  const runs = [...session.runsOf(props.pipelineId), ...stages.value.flatMap((entry) => entry.runs)];
  return new Map(runs.map((run) => [run.id, run]));
});
/** A run just queued here, until a read lists it. */
const submitted = shallowRef<RunModel>();
watch(knownRuns, (rows) => {
  if (submitted.value && rows.has(submitted.value.id)) submitted.value = undefined;
});
const recent = computed(() => {
  const rows = [...knownRuns.value.values()];
  if (submitted.value && !knownRuns.value.has(submitted.value.id)) rows.push(submitted.value);
  return rows.sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || b.id.localeCompare(a.id));
});
const selectedStage = computed(() => stages.value.find((item) => item.type === stage.value));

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
          ? { kind: PlaceKind.Pipeline, id: pipeline.id, ...canvasTab }
          : { kind: PlaceKind.Source, id: pipeline.contentSourceId, tab: ContentSourceTab.Pipelines }
      "
      :label="stage ? session.pipelineLabel(pipeline) : session.sourceName(pipeline.contentSourceId)"
    />
    <header class="flex flex-wrap items-start justify-between gap-4">
      <div class="flex min-w-0 grow basis-64 flex-col gap-2">
        <h1 class="text-2xl font-semibold tracking-tight wrap-anywhere">
          {{ stage ? texts.page.stagePipeline(workLabelOf(stage)) : session.pipelineLabel(pipeline) }}
        </h1>
        <p v-if="autoOff && pipeline.autoOff" class="text-sm text-muted-foreground" v-bind="{ 'data-auto-off': '' }">
          {{ autoOff.detail }} ·
          <ConsoleLink
            :to="{ kind: PlaceKind.Pipeline, id: pipeline.id, run: pipeline.autoOff.runId }"
            class="rounded-sm font-medium text-primary underline-offset-4 hover:underline"
            :class="['relative', CoarseHitArea.After, FocusRing.Default]"
            v-bind="{ 'aria-label': texts.page.openTurnedOffRun }"
          >
            {{ texts.theRun }}
          </ConsoleLink>
        </p>
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <ContentSourceStatePill v-if="source && unavailableReason" :source="source" />
        <InertPill v-if="pipeline.status !== PipelineStatus.Active" :variant="InertPillVariant.Warning">
          {{ wordsOfCode(texts.statuses, pipeline.status) }}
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
          {{ pipeline.status === PipelineStatus.Active ? texts.page.pause : texts.page.resume }}
        </Button>
        <a
          v-if="selectedStage?.catalog?.url.startsWith('https://')"
          :href="selectedStage.catalog.url"
          target="_blank"
          rel="noopener noreferrer"
          class="text-sm font-medium text-primary hover:underline"
          :class="['relative', CoarseHitArea.After]"
        >
          {{ `${selectedStage.catalog.label} ↗` }}
        </a>
      </div>
    </header>
    <nav :aria-label="texts.page.views" class="flex flex-wrap gap-x-1 border-b border-border">
      <ConsoleLink
        v-for="view in tabs"
        :key="view.id"
        :to="{ ...place, tab: view.id }"
        v-bind="{ 'aria-current': tab === view.id ? 'page' : undefined }"
        class="border-b-2 px-2 py-2.5 text-sm font-medium transition min-[375px]:px-3 sm:px-4"
        :class="
          tab === view.id
            ? 'border-primary text-foreground'
            : 'border-transparent text-muted-foreground hover:text-foreground'
        "
      >
        {{ view.label }}
      </ConsoleLink>
    </nav>
    <OrientationGate v-if="tab === PipelineTab.Canvas" :blocked="GateOrientation.Portrait" :labels="texts.canvas.gate">
      <PipelineCanvas
        :pipeline-id="pipeline.id"
        :content-source-id="pipeline.contentSourceId"
        :label="session.pipelineLabel(pipeline)"
        :stages="stages"
        :state="stageState"
        :runs="recent"
        :opened-runs="openedRuns"
        :stage="stage"
        :unavailable-reason="unavailableReason"
        :is-paused="pipeline.status !== PipelineStatus.Active"
        :is-refreshing="isRefreshing"
        :retry="refresh"
        @updated="stageUpdated"
        @open="openRuns"
      />
      <template #alternative>
        <ConsoleLink
          :to="{ ...place, tab: PipelineTab.Overview }"
          class="rounded-sm text-sm font-medium text-primary underline-offset-4 hover:underline"
          :class="['relative', CoarseHitArea.After, FocusRing.Default]"
        >
          {{ texts.canvas.gateAlternative }}
        </ConsoleLink>
      </template>
    </OrientationGate>
    <template v-else-if="tab === PipelineTab.Overview && isInstagram">
      <ContentSourcePipelinesTab v-if="source" :source="source" :profile-pipeline-id="pipeline.id" />
      <p v-else role="status" class="text-sm text-muted-foreground">{{ texts.page.sourceUnavailable }}</p>
    </template>
    <PipelineOverview
      v-else-if="tab === PipelineTab.Overview"
      :content-source-id="pipeline.contentSourceId"
      :pipeline-id="pipeline.id"
      :stages="stages"
      :state="stageState"
      :runs="recent"
      :stage="stage"
      :unavailable-reason="unavailableReason"
      :is-refreshing="isRefreshing"
      :retry="refresh"
      @updated="stageUpdated"
    />
    <PipelineLogs
      v-else-if="tab === PipelineTab.Logs"
      :content-source-id="pipeline.contentSourceId"
      :pipeline-id="pipeline.id"
      :stages="stages"
      :state="stageState"
      :runs="recent"
      :run-id="runId"
      :stage="stage"
      :is-instagram="isInstagram"
      :retry="refresh"
    />
    <PipelineDiscoveries v-else :pipeline-id="pipeline.id" :content-source-id="pipeline.contentSourceId" />
  </div>
  <section v-else class="grid gap-3" :aria-label="texts.one">
    <BackLink
      v-if="canRead && pipelineState !== ReadState.Loading"
      :to="{ kind: PlaceKind.Pipelines }"
      :label="texts.title"
    />
    <h1 class="text-2xl font-semibold">{{ texts.one }}</h1>
    <p v-if="!canRead" class="text-sm text-muted-foreground">{{ texts.noAccess }}</p>
    <p v-else-if="pipelineState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
      {{ texts.page.loading }}
    </p>
    <template v-else>
      <p v-if="isReadKnown(pipelineState)" class="text-sm text-muted-foreground">
        {{ texts.page.notFound }}
      </p>
      <ReadFailure :what="texts.read.pipelines" :state="pipelineState" :retry="session.refresh" />
    </template>
  </section>
</template>
