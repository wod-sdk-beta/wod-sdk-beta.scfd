<script setup lang="ts">
import { computed } from 'vue';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import { type ContentSourceOverviewModel, PlatformInstanceType } from '../../contracts';
import { ChoicePicker } from '../../to-extract/presentation/forms/choicePicker';
import ConsoleLink from './ConsoleLink.vue';
import { RunsTexts } from './texts/runs/RunsTexts';
import { SettingsTexts } from './texts/settings/SettingsTexts';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { inStageOrder } from './PipelineActivity';
import { useScfdConsole } from './ScfdConsole';
import { usePipelineStages } from './UsePipelineStages';
import PipelineStageCard from './PipelineStageCard.vue';
import ContentSourceProfilePipelines from './ContentSourceProfilePipelines.vue';
import { contentSourceProfileSchema } from './ContentSourceProfileSchema';
import { useContentSourceCapabilities } from './UseContentSourceCapabilities';
import { useContentSourceModelProcessing } from './UseContentSourceModelProcessing';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import { Padding, Radius } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { ContentSourceTab } from './ContentSourceTab';

const props = defineProps<{ source: ContentSourceOverviewModel; profilePipelineId?: string }>();
const session = useScfdConsole();
const texts = SettingsTexts;
const stageName = RunsTexts.work.postContentProcessing;
const isInstagram = computed(() => props.source.platformInstanceType === PlatformInstanceType.Instagram);
const { capabilities } = useContentSourceCapabilities(() => props.source.contentSourceId);
const profileSchema = computed(() => contentSourceProfileSchema(capabilities.value?.configuration.scopeSchema));
const usesPublisherProfile = computed(() => isInstagram.value || !!profileSchema.value?.fixedUrl);
const unavailableReason = computed(() => contentSourceUnavailableReason(props.source));
const { mode, label: processLabel } = useContentSourceModelProcessing(() => props.source.contentSourceId);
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

/** Reads the stages again; the session's write already read the pool. */
function stageUpdated() {
  void refresh();
}
</script>

<template>
  <div v-if="usesPublisherProfile" class="grid min-w-0 gap-4">
    <ContentSourceProfilePipelines :source="source" :schema="profileSchema" :pipeline-id="profilePipelineId" />
    <article v-if="isInstagram" class="min-w-0">
      <Card :padding="Padding.Xl" :radius="Radius.Xxl" class="grid min-w-0 gap-3">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <h2 class="text-sm font-semibold">{{ stageName }}</h2>
          <span v-if="processLabel" class="text-sm font-medium">{{ processLabel }}</span>
        </div>
        <p class="text-sm text-muted-foreground">
          {{ mode ? texts.stages.processNotes[mode] : texts.stages.modeUnknown }}
        </p>
        <ConsoleLink
          :to="{ kind: PlaceKind.Source, id: source.contentSourceId, tab: ContentSourceTab.Processed }"
          class="text-sm text-primary underline-offset-2 hover:underline"
        >
          {{ texts.stages.viewProcessed }}
        </ConsoleLink>
      </Card>
    </article>
  </div>
  <div v-else class="@container grid min-w-0 gap-4">
    <p v-if="!client" class="text-sm text-muted-foreground">{{ texts.stages.noConnection }}</p>
    <p v-else-if="!sections.length" class="text-sm text-muted-foreground">
      {{ texts.stages.noSections }}
    </p>
    <template v-else>
      <div v-if="sections.length > 1" class="grid w-full min-w-0 gap-1 text-sm sm:w-72">
        <span>{{ texts.stages.section }}</span>
        <ChoicePicker
          :model-value="pipelineId"
          :choices="choices"
          :label="texts.stages.section"
          @update:model-value="session.focusedPipelineId.value = $event"
        />
      </div>
      <!-- A failed refresh keeps the cards, so an edit under way in one is not lost. -->
      <ReadFailure :what="texts.read.stages" :state="state" :retry="refresh" />
      <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
        {{ texts.stages.loading }}
      </p>
      <p v-else-if="isReadKnown(state) && !stages.length" class="text-sm text-muted-foreground">
        {{ texts.stages.none }}
      </p>
      <section
        v-else-if="stages.length"
        class="grid min-w-0 gap-4 @4xl:grid-cols-3"
        :aria-label="texts.stages.pipelines"
      >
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
