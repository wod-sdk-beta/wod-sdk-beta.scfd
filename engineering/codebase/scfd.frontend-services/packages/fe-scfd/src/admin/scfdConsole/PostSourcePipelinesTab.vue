<script setup lang="ts">
import { computed } from 'vue';
import { Card } from '@wow-two-beta/fe/presentation/display';
import { type ModelProcessingModeType, type PostSourceOverviewModel, PostSourceFamily } from '../../contracts';
import ChoicePicker from './ChoicePicker.vue';
import ConsoleLink from './ConsoleLink.vue';
import { inStageOrder } from './PipelineActivity';
import { useScfdConsole } from './ScfdConsole';
import { usePipelineStages } from './UsePipelineStages';
import PipelineStageCard from './PipelineStageCard.vue';
import PostSourceProfilePipelines from './PostSourceProfilePipelines.vue';
import { postSourceProfileSchema } from './PostSourceProfileSchema';
import { ModelProcessingChoices, usePostSourceModelProcessing } from './UsePostSourceModelProcessing';
import { Padding, Radius } from '@wow-two-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { PostSourceTab } from './PostSourceTab';

const props = defineProps<{ source: PostSourceOverviewModel; profilePipelineId?: string }>();
const session = useScfdConsole();
const isInstagram = computed(() => props.source.family === PostSourceFamily.Instagram);
const profileSchema = computed(() =>
  postSourceProfileSchema(session.capabilities.value[props.source.postSourceId]?.configuration.scopeSchema),
);
const usesPublisherProfile = computed(() => isInstagram.value || !!profileSchema.value?.fixedUrl);
const { mode, canManage, canUpdate, setMode } = usePostSourceModelProcessing(() => props.source.postSourceId);
const processLabel = computed(() => ModelProcessingChoices.find((choice) => choice.value === mode.value)?.label);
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
const { client, stages, loading, error, refresh } = usePipelineStages(pipelineId);
/** The stage cards in stage order (PPC, PFC, PCP), three across when the tab is wide enough. */
const orderedStages = computed(() => inStageOrder(stages.value));
</script>

<template>
  <div v-if="usesPublisherProfile" class="grid min-w-0 gap-4">
    <PostSourceProfilePipelines :source="source" :schema="profileSchema" :pipeline-id="profilePipelineId" />
    <article v-if="isInstagram" class="min-w-0">
      <Card :padding="Padding.Xl" :radius="Radius.Xxl" class="grid min-w-0 gap-3">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <h2 class="text-sm font-semibold">Post Content Processing</h2>
          <div v-if="canManage && mode" class="w-44 max-w-full">
            <ChoicePicker
              :model-value="mode"
              :choices="ModelProcessingChoices"
              :label="`Model processing for ${source.name}`"
              :is-disabled="!canUpdate"
              @update:model-value="setMode"
            />
          </div>
          <span v-else-if="processLabel" class="text-sm font-medium">{{ processLabel }}</span>
        </div>
        <p class="text-sm text-muted-foreground">
          {{ mode ? processNotes[mode] : 'Model processing status is unavailable.' }}
        </p>
        <ConsoleLink
          v-if="session.canReadProcessed.value"
          :to="{ kind: PlaceKind.Source, id: source.postSourceId, tab: PostSourceTab.Processed }"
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
      <p v-if="error" class="text-sm text-destructive" role="alert">Stages could not be loaded.</p>
      <p v-else-if="loading" class="text-sm text-muted-foreground" role="status">Loading stages…</p>
      <p v-else-if="!stages.length" class="text-sm text-muted-foreground">No stages are configured.</p>
      <section v-else class="grid min-w-0 gap-4 @4xl:grid-cols-3" aria-label="Section pipelines">
        <PipelineStageCard
          v-for="stage in orderedStages"
          :key="`${pipelineId}:${stage.type}`"
          :stage="stage"
          :pipeline-id="pipelineId"
          @updated="refresh()"
        />
      </section>
    </template>
  </div>
</template>
