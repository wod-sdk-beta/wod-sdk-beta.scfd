<script setup lang="ts">
import { computed, ref } from 'vue';
import { CoarseHitArea, FocusRing, Padding } from '@wod-sdk-beta/fe/foundation/styles';
import { Card, InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type PipelineStageKind, type PipelineStageModel, type RunModel, WorkType } from '../../contracts';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import { useTextFilterAddress } from '../../to-extract/router/hooks/UseFilterAddress';
import { activeRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import { modelOfStage, RunTones, WorkInitials, workLabelOf } from './PipelineActivity';
import { PipelineTab } from './PipelineTab';
import { PlaceKind } from './PlaceKind';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import RunAuditPanel from './RunAuditPanel.vue';
import RunFacts from './RunFacts.vue';
import { statusWords } from './RunWords';
import { useScfdConsole } from './ScfdConsole';
import { useConsoleAddress } from './UseConsoleAddress';

/** The run filter that keeps every stage's runs. @internal */
const AllStages = 'all';

/** A pipeline's Logs: the log of one run, the latest unless one is chosen, beside the run history. */
defineOptions({ name: 'PipelineLogs' });

const props = defineProps<{
  contentSourceId: string;
  pipelineId: string;
  stages: readonly PipelineStageModel[];
  /** How far the read of the stages has got. */
  state: ReadState;
  /** The pipeline's known runs, newest first, a run just queued among them. */
  runs: readonly RunModel[];
  /** The run whose log is shown in place of the latest. */
  runId?: string | undefined;
  /** The one stage whose runs are listed; every stage when absent. */
  stage?: PipelineStageKind | undefined;
  /** Whether the runs read an Instagram profile, whose collection is one capture. */
  isInstagram: boolean;
  retry: () => unknown;
}>();

const session = useScfdConsole();
const { runsState } = session;
const texts = computed(() => consoleTexts().pipelines);
const kind = ref<WorkType | typeof AllStages>(AllStages);
useTextFilterAddress(
  { stage: { state: kind, unset: AllStages, choices: Object.values(WorkType) } },
  useConsoleAddress(),
);
/** The pipeline's page, the history kept to its chosen stage as a run is opened from it. */
const place = computed(() => ({
  kind: PlaceKind.Pipeline,
  id: props.pipelineId,
  ...(props.stage ? { stage: props.stage } : kind.value === AllStages ? {} : { filter: kind.value }),
}));
const kinds = computed(() => [
  ...new Set([
    ...props.stages.map((stage) => stage.type),
    ...props.runs.map((run) => run.type),
    // The address may name a stage before the section's stages are read, or one it has no run of.
    ...(kind.value === AllStages ? [] : [kind.value]),
  ]),
]);
const choices = computed(() => [
  { value: AllStages, label: texts.value.page.allStages },
  ...kinds.value.map((value) => ({ value, label: workLabel(value) })),
]);
const filter = computed(() => props.stage ?? kind.value);
const history = computed(() =>
  filter.value === AllStages ? props.runs : props.runs.filter((run) => run.type === filter.value),
);
const current = computed(() => activeRun(history.value));
const selectedId = computed(() => props.runId ?? current.value?.id ?? history.value[0]?.id);
const selectedRun = computed(() => props.runs.find((run) => run.id === selectedId.value));
/** The model the selected run's stage calls. */
const model = computed(() => modelOfStage(props.stages.find((item) => item.type === selectedRun.value?.type)));
const isLoading = computed(() => runsState.value === ReadState.Loading || props.state === ReadState.Loading);
/** What an empty run list says: still reading, unreadable, or truly none. */
const noRunsWords = computed(() => {
  const { loadingRuns, page } = texts.value;
  if (isLoading.value) return loadingRuns;
  if (runsState.value === ReadState.Unavailable) return page.runsNotLoaded;
  return filter.value === AllStages ? page.noRuns : page.noRunsForPipeline;
});

function workLabel(type: WorkType) {
  return type === WorkType.Capture && props.isInstagram ? texts.value.page.capture : workLabelOf(type);
}

const retryRuns = () => Promise.all([session.retryRuns(), props.retry()]);
</script>

<template>
  <div class="grid min-w-0 items-start gap-5 @5xl:grid-cols-[minmax(0,1fr)_22rem]">
    <section class="min-w-0" :aria-label="texts.page.runMonitor">
      <Card :padding="Padding.Xl" class="grid min-w-0 gap-4">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <h2 class="font-semibold">
            {{ runId ? texts.page.selectedRun : current ? texts.page.currentRun : texts.page.latestRun }}
          </h2>
          <ConsoleLink
            v-if="runId"
            :to="{ ...place, tab: PipelineTab.Logs }"
            class="text-sm font-medium text-primary hover:underline"
            :class="['relative', CoarseHitArea.After]"
          >
            {{ texts.page.followLive }}
          </ConsoleLink>
          <InertPill v-else :variant="InertPillVariant.Outline">{{ texts.page.followingLive }}</InertPill>
        </div>
        <RunAuditPanel
          v-if="selectedId"
          :key="selectedId"
          :run-id="selectedId"
          :initial-run="selectedRun"
          :content-source-id="contentSourceId"
          :pipeline-id="pipelineId"
          :stage="stage"
          :model="model"
          embedded
        />
        <p v-else class="text-sm text-muted-foreground" role="status">{{ noRunsWords }}</p>
      </Card>
    </section>
    <section class="min-w-0" :aria-label="texts.page.runHistory">
      <Card :padding="Padding.Xl" class="grid min-w-0 gap-3">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <div class="flex flex-wrap items-center gap-2">
            <h2 class="font-semibold">{{ texts.page.runHistory }}</h2>
            <InertPill
              v-if="runsState === ReadState.Stale"
              :variant="InertPillVariant.Warning"
              v-bind="{ 'data-runs-stale': '' }"
            >
              {{ texts.page.stale }}
            </InertPill>
          </div>
          <div v-if="!stage && kinds.length" class="max-w-44 min-w-36 flex-1">
            <ChoicePicker v-model="kind" :choices="choices" :label="texts.page.filterByStage" />
          </div>
        </div>
        <ReadFailure
          :what="texts.read.runs"
          :state="runsState"
          :retry="retryRuns"
          v-bind="{ 'data-runs-failed': '' }"
        />
        <p v-if="!history.length && isLoading" class="text-sm text-muted-foreground" role="status">
          {{ texts.loadingRuns }}
        </p>
        <p v-else-if="!history.length && runsState !== ReadState.Unavailable" class="text-sm text-muted-foreground">
          {{ texts.page.noMatchingRuns }}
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
                  <span class="relative text-sm font-medium" v-bind="{ 'data-run-stage': run.type }">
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
</template>
