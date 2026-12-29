<script setup lang="ts">
import { computed } from 'vue';
import type { PipelineStageKind, PipelineStageModel, RunModel } from '../../contracts';
import { activeRun } from './ConsoleFormat';
import { consoleTexts } from './ConsoleLanguage';
import { isReadKnown } from './ConsoleRead';
import { inStageOrder, modelOfStage } from './PipelineActivity';
import PipelineStageCard from './PipelineStageCard.vue';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import RunAuditPanel from './RunAuditPanel.vue';

/** A pipeline's Overview: a card per stage, or one stage's card beside the steps of its latest run. */
defineOptions({ name: 'PipelineOverview' });

const props = defineProps<{
  contentSourceId: string;
  pipelineId: string;
  stages: readonly PipelineStageModel[];
  /** How far the read of the stages has got. */
  state: ReadState;
  /** The pipeline's known runs, newest first, a run just queued among them. */
  runs: readonly RunModel[];
  /** The one stage to show; every stage when absent. */
  stage?: PipelineStageKind | undefined;
  /** Why this host cannot run the source. */
  unavailableReason?: string | undefined;
  /** The stages are read back after a change. */
  isRefreshing: boolean;
  retry: () => unknown;
}>();
const emit = defineEmits<{ updated: [run?: RunModel] }>();

const texts = computed(() => consoleTexts().pipelines);
const orderedStages = computed(() => inStageOrder(props.stages));
const selectedStage = computed(() => props.stages.find((item) => item.type === props.stage));
const latestRun = computed(() => {
  const own = props.runs.filter((run) => run.type === props.stage);
  return activeRun(own) ?? own[0];
});
</script>

<template>
  <div class="grid min-w-0 gap-5">
    <ReadFailure :what="texts.read.stages" :state="state" :retry="retry" />
    <p v-if="state === ReadState.Loading" role="status" class="text-sm text-muted-foreground">
      {{ texts.loading }}
    </p>
    <!-- Wide: the run and its canvas in the main column beside the stage card. Narrow: the stage card first. -->
    <div v-if="selectedStage" class="grid min-w-0 items-start gap-5 @5xl:grid-cols-[minmax(0,1fr)_22rem]">
      <aside :aria-label="texts.page.stage" class="min-w-0 @5xl:col-start-2 @5xl:row-start-1">
        <PipelineStageCard
          :stage="selectedStage"
          :pipeline-id="pipelineId"
          :show-detail-link="false"
          :unavailable-reason="unavailableReason"
          :is-refreshing="isRefreshing"
          @updated="emit('updated', $event)"
        />
      </aside>
      <div class="@container/main min-w-0 @5xl:col-start-1 @5xl:row-start-1">
        <RunAuditPanel
          :key="latestRun?.id ?? selectedStage.type"
          :run-id="latestRun?.id"
          :initial-run="latestRun"
          :content-source-id="contentSourceId"
          :pipeline-id="pipelineId"
          :stage="selectedStage.type"
          :operation-keys="selectedStage.operationKeys ?? []"
          :model="modelOfStage(selectedStage)"
          canvas
          embedded
        />
      </div>
    </div>
    <p v-else-if="stage && (isReadKnown(state) || state === ReadState.Missing)" class="text-sm text-muted-foreground">
      {{ texts.page.unavailable }}
    </p>
    <section v-else-if="!stage" class="grid min-w-0 gap-5 @4xl:grid-cols-3" :aria-label="texts.page.sectionPipelines">
      <PipelineStageCard
        v-for="entry in orderedStages"
        :key="entry.type"
        :stage="entry"
        :pipeline-id="pipelineId"
        :unavailable-reason="unavailableReason"
        :is-refreshing="isRefreshing"
        @updated="emit('updated', $event)"
      />
    </section>
  </div>
</template>
