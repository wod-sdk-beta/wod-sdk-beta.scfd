<script setup lang="ts">
import { computed } from 'vue';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { type ModelProcessingModeType, type ContentSourceOverviewModel, PlatformInstanceType } from '../../contracts';
import ChoicePicker from './ChoicePicker.vue';
import ConsoleLink from './ConsoleLink.vue';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { inStageOrder } from './PipelineActivity';
import { useScfdConsole } from './ScfdConsole';
import { usePipelineStages } from './UsePipelineStages';
import PipelineStageCard from './PipelineStageCard.vue';
import ContentSourceProfilePipelines from './ContentSourceProfilePipelines.vue';
import { contentSourceProfileSchema } from './ContentSourceProfileSchema';
import { useContentSourceModelProcessing } from './UseContentSourceModelProcessing';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import { Padding, Radius } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { ContentSourceTab } from './ContentSourceTab';

const props = defineProps<{ source: ContentSourceOverviewModel; profilePipelineId?: string }>();
const session = useScfdConsole();
const isInstagram = computed(() => props.source.platformInstanceType === PlatformInstanceType.Instagram);
const profileSchema = computed(() =>
  contentSourceProfileSchema(session.capabilities.value[props.source.contentSourceId]?.configuration.scopeSchema),
);
const usesPublisherProfile = computed(() => isInstagram.value || !!profileSchema.value?.fixedUrl);
const unavailableReason = computed(() => contentSourceUnavailableReason(props.source));
const { mode, label: processLabel } = useContentSourceModelProcessing(() => props.source.contentSourceId);
const processNotes: Readonly<Record<ModelProcessingModeType, string>> = {
  auto: 'New posts are queued for tagging automatically.',
  manual: 'Posts are processed when an operator requests it.',
  off: 'Model processing is off for this source.',
};
const sections = computed(() => props.source.sections);
const choices = computed(() =>
  sections.value.map(({ pipelineId }) => ({ value: pipelineId, label: session.sectionLabel(pipelineId) })),
);
const pipelineId = computed(() =>
  usesPublisherProfile.value
    ? ''
    : sections.value.some((item) => item.pipelineId === session.focusedPipelineId.value)
      ? session.focusedPipelineId.value
      : (sections.value[0]?.pipelineId ?? ''),
);
const { client, stages, state, isRefreshing, refresh } = usePipelineStages(pipelineId);
/** The stage cards in stage order (PPC, PFC, PCP), three across when the tab is wide enough. */
const orderedStages = computed(() => inStageOrder(stages.value));

function stageUpdated() {
  void refresh();
  // Settings writes a pipeline's schedules back whole, the stages' too, so the pool reads the change as well.
  void session.refresh();
}
</script>

<template>
  <div v-if="usesPublisherProfile" class="grid min-w-0 gap-4">
    <ContentSourceProfilePipelines :source="source" :schema="profileSchema" :pipeline-id="profilePipelineId" />
    <article v-if="isInstagram" class="min-w-0">
      <Card :padding="Padding.Xl" :radius="Radius.Xxl" class="grid min-w-0 gap-3">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <h2 class="text-sm font-semibold">Post Content Processing</h2>
          <span v-if="processLabel" class="text-sm font-medium">{{ processLabel }}</span>
        </div>
        <p class="text-sm text-muted-foreground">
          {{ mode ? processNotes[mode] : 'Model processing status is unavailable.' }}
        </p>
        <ConsoleLink
          v-if="session.canReadProcessed.value"
          :to="{ kind: PlaceKind.Source, id: source.contentSourceId, tab: ContentSourceTab.Processed }"
          class="text-sm text-primary underline-offset-2 hover:underline"
        >
          View processed posts
        </ConsoleLink>
      </Card>
    </article>
  </div>
  <div v-else class="@container grid min-w-0 gap-4">
    <p v-if="!client" class="text-sm text-muted-foreground">Source stages are unavailable for this connection.</p>
    <p v-else-if="!sections.length" class="text-sm text-muted-foreground">
      Add a source section to configure its stages.
    </p>
    <template v-else>
      <div v-if="sections.length > 1" class="grid w-full min-w-0 gap-1 text-sm sm:w-72">
        <span>Section</span>
        <ChoicePicker
          :model-value="pipelineId"
          :choices="choices"
          label="Section"
          @update:model-value="session.focusedPipelineId.value = $event"
        />
      </div>
      <!-- A failed refresh keeps the cards, so an edit under way in one is not lost. -->
      <ReadFailure what="The stages" :state="state" :retry="refresh" />
      <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">Loading stages…</p>
      <p v-else-if="isReadKnown(state) && !stages.length" class="text-sm text-muted-foreground">
        No stages are configured.
      </p>
      <section v-else-if="stages.length" class="grid min-w-0 gap-4 @4xl:grid-cols-3" aria-label="Section pipelines">
        <PipelineStageCard
          v-for="stage in orderedStages"
          :key="`${pipelineId}:${stage.type}`"
          :stage="stage"
          :pipeline-id="pipelineId"
          :unavailable-reason="unavailableReason"
          :is-refreshing="isRefreshing"
          @updated="stageUpdated"
        />
      </section>
    </template>
  </div>
</template>
