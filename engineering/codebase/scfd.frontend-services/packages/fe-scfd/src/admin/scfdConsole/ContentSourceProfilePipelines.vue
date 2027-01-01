<script setup lang="ts">
import { computed } from 'vue';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { Card, InertPill } from '@wod-sdk-beta/fe/presentation/display';
import { SwitchInput } from '@wod-sdk-beta/fe/presentation/forms';
import {
  type PipelineModel,
  type ContentSourceOverviewModel,
  PipelineStatus,
  ContentSourceStatus,
  ScfdScopeConstants,
} from '../../contracts';
import { wordsOfCode } from './CodeWords';
import ConsoleLink from './ConsoleLink.vue';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { SettingsTexts } from './texts/settings/SettingsTexts';
import { useScfdConsole } from './ScfdConsole';
import { activeRun } from './ConsoleFormat';
import ContentSourceProfileForm from './ContentSourceProfileForm.vue';
import type { ContentSourceProfileSchema } from './ContentSourceProfileSchema';
import { contentSourceUnavailableReason } from './ContentSourcePresentation';
import { sameSection } from './ContentSourceSections';
import { useContentSourceCapabilities } from './UseContentSourceCapabilities';
import { Padding, Radius } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { PipelineTab } from './PipelineTab';
import { isReadKnown } from './ConsoleRead';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';

/** Runs and bounds the source's saved publisher pipelines without creating schedules; `isFlat` drops its card. */
defineOptions({ name: 'ContentSourceProfilePipelines' });
const props = defineProps<{
  source: ContentSourceOverviewModel;
  schema?: ContentSourceProfileSchema;
  pipelineId?: string;
  /** Draws no shell of its own: the parent panel is the card. */
  isFlat?: boolean;
}>();
const session = useScfdConsole();
const texts = SettingsTexts;
const { pending, pipelineState } = session;
const pipelines = computed(() =>
  session.pipelines.value.filter(
    (pipeline) =>
      pipeline.contentSourceId === props.source.contentSourceId &&
      (!props.pipelineId || pipeline.id === props.pipelineId),
  ),
);
const canManage = computed(() => session.canOperate.value && session.can(ScfdScopeConstants.pipelinesManage));
const canRun = computed(() => session.can(ScfdScopeConstants.pipelinesRun));
const canCapture = computed(() => session.canCapture(props.source.contentSourceId));
const {
  capabilities,
  error: capabilityError,
  retry,
} = useContentSourceCapabilities(() => props.source.contentSourceId);
const loading = computed(() => !capabilityError.value && !capabilities.value);
/** An unavailable source has no profile schema to offer, yet keeps its saved profiles, switches and history. */
const unavailableReason = computed(() => contentSourceUnavailableReason(props.source));

function canCaptureProfile(pipeline: PipelineModel) {
  return (
    !pending.value &&
    !unavailableReason.value &&
    canRun.value &&
    canCapture.value &&
    props.source.contentSourceStatus === ContentSourceStatus.Active &&
    pipeline.status === PipelineStatus.Active &&
    pipeline.contentSourceId === props.source.contentSourceId &&
    !!pipeline.scope.url &&
    (!props.schema?.fixedUrl || sameSection(pipeline.scope.url, props.schema.fixedUrl)) &&
    session.localWorkerEnabled.value !== false &&
    !activeRun(session.runsOf(pipeline.id))
  );
}
function captureProfile(pipeline: PipelineModel) {
  if (canCaptureProfile(pipeline)) void session.startRun(pipeline.id, 'capture');
}
</script>

<template>
  <component
    :is="isFlat ? 'div' : Card"
    class="grid min-w-0 gap-3"
    v-bind="isFlat ? {} : { padding: Padding.Xl, radius: Radius.Xxl }"
  >
    <component :is="isFlat ? 'h3' : 'h2'" class="text-sm font-semibold">{{ texts.capture.title }}</component>
    <p v-if="unavailableReason" class="text-sm text-muted-foreground" role="status">{{ unavailableReason }}</p>
    <ReadFailure
      v-else-if="!schema && capabilityError"
      :what="texts.read.captureSettings"
      :state="ReadState.Unavailable"
      :retry="retry"
    />
    <p v-else-if="!schema" class="text-sm text-muted-foreground" role="status">
      {{ loading ? texts.capture.loading : texts.capture.unavailable }}
    </p>
    <template v-if="schema || unavailableReason">
      <p
        v-if="schema?.fixedUrl && (pipelines.length || !canManage)"
        class="text-sm text-muted-foreground wrap-anywhere"
      >
        {{ schema.fixedUrl }}
      </p>
      <p v-if="!canCapture && !unavailableReason" class="text-sm text-muted-foreground" role="status">
        {{ texts.readerNotReady }}
      </p>
      <ReadFailure :what="texts.read.profiles" :state="pipelineState" :retry="session.refresh" />
      <template v-if="isReadKnown(pipelineState)">
        <ContentSourceProfileForm
          v-if="schema && canManage && !pipelineId && (!schema.fixedUrl || !pipelines.length)"
          :content-source-id="source.contentSourceId"
          :schema="schema"
        />
        <p v-else-if="!pipelines.length" class="text-sm text-muted-foreground">{{ texts.capture.noProfiles }}</p>
      </template>
      <div v-for="pipeline in pipelines" :key="pipeline.id" class="grid min-w-0 gap-3 border-t border-border pt-3">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <component :is="isFlat ? 'h4' : 'h3'" class="min-w-0 wrap-anywhere text-sm font-semibold">
            {{ pipeline.name || source.name }}
          </component>
          <div class="flex flex-wrap items-center gap-2 text-sm">
            <Button
              v-if="canRun"
              :variant="ButtonVariant.Outline"
              :is-disabled="!canCaptureProfile(pipeline)"
              :aria-label="texts.capture.nowOf(pipeline.name || source.name)"
              @click="captureProfile(pipeline)"
            >
              {{ texts.capture.now }}
            </Button>
            <template v-if="canManage">
              <span>{{ texts.capture.enabled }}</span>
              <SwitchInput
                :model-value="pipeline.status === PipelineStatus.Active"
                :is-disabled="pending || !['active', 'paused'].includes(pipeline.status)"
                v-bind="{ 'aria-label': texts.capture.enable(pipeline.name || source.name) }"
                @update:model-value="(on: boolean) => session.setPipelinePaused(pipeline.id, !on)"
              />
            </template>
            <InertPill
              v-else-if="pipeline.status !== PipelineStatus.Active"
              v-bind="{ 'data-pipeline-state': pipeline.status }"
            >
              {{ wordsOfCode(PipelinesTexts.statuses, pipeline.status) }}
            </InertPill>
          </div>
        </div>
        <ContentSourceProfileForm
          v-if="schema && canManage"
          :content-source-id="source.contentSourceId"
          :schema="schema"
          :pipeline="pipeline"
        />
        <p v-if="canRun && !unavailableReason" class="text-xs text-muted-foreground">
          {{ texts.capture.runsOnce }}
        </p>
        <ConsoleLink
          :to="{ kind: PlaceKind.Pipeline, id: pipeline.id, tab: PipelineTab.Logs }"
          class="text-sm text-primary underline-offset-2 hover:underline"
        >
          {{ texts.capture.history }}
        </ConsoleLink>
      </div>
    </template>
  </component>
</template>
