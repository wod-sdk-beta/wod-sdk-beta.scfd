<script setup lang="ts">
import { computed } from 'vue';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { Card } from '@wow-two-beta/fe/presentation/display';
import { SwitchInput } from '@wow-two-beta/fe/presentation/forms';
import {
  type PipelineModel,
  type SourceOverviewModel,
  PipelineState,
  SourcePermission,
  SourceState,
} from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import { useScfdConsole } from './ScfdConsole';
import { activeRun } from './PipelineActivity';
import SourceProfileForm from './SourceProfileForm.vue';
import type { SourceProfileSchema } from './SourceProfileSchema';
import { sameSection } from './SourceSections';
import { Size, Padding, Radius } from '@wow-two-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { PipelineTab } from './PipelineTab';

/**
 * Runs and bounds the current source's saved publisher pipelines without creating schedules. On its own it is a content
 * card; with `isFlat` it sits in a panel that already is one, so no card nests in a card.
 */
defineOptions({ name: 'SourceProfilePipelines' });
const props = defineProps<{
  source: SourceOverviewModel;
  schema?: SourceProfileSchema;
  pipelineId?: string;
  /** Draws no shell of its own: the parent panel is the card. */
  isFlat?: boolean;
}>();
const session = useScfdConsole();
const { pending } = session;
const pipelines = computed(() =>
  session.pipelines.value.filter(
    (pipeline) =>
      pipeline.sourceId === props.source.sourceId && (!props.pipelineId || pipeline.id === props.pipelineId),
  ),
);
const canManage = computed(() => session.canOperate.value && session.canWrite('pipelines:manage'));
const canCapture = computed(() => session.canCapture(props.source.sourceId));
const capabilityError = computed(() => session.capabilityErrors.value[props.source.sourceId]);
const loading = computed(() => !capabilityError.value && !session.capabilities.value[props.source.sourceId]);
const sourceState = computed(() => props.source.sourceState ?? session.sourceOf(props.source.sourceId)?.state);

function canCaptureProfile(pipeline: PipelineModel) {
  const permission = props.source.permission ?? session.sourceOf(props.source.sourceId)?.permission;
  return (
    !pending.value &&
    session.canWrite('pipelines:run') &&
    canCapture.value &&
    sourceState.value === SourceState.Active &&
    (!permission || permission === SourcePermission.Open || permission === SourcePermission.Granted) &&
    pipeline.state === PipelineState.Active &&
    pipeline.sourceId === props.source.sourceId &&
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
    <component :is="isFlat ? 'h3' : 'h2'" class="text-sm font-semibold">Capture</component>
    <div v-if="!schema" class="flex flex-wrap items-center gap-3">
      <p class="text-sm text-muted-foreground" role="status">
        {{ loading ? 'Loading capture settings…' : 'Capture settings are unavailable for this connection.' }}
      </p>
      <Button
        v-if="capabilityError"
        :variant="ButtonVariant.Outline"
        :size="Size.Sm"
        @click="session.retryCapabilities(source.sourceId)"
      >
        Retry capture settings
      </Button>
    </div>
    <template v-else>
      <p v-if="schema.fixedUrl && (pipelines.length || !canManage)" class="text-sm text-muted-foreground wrap-anywhere">
        {{ schema.fixedUrl }}
      </p>
      <p v-if="!canCapture" class="text-sm text-muted-foreground" role="status">
        This source’s reader cannot collect on this server yet.
      </p>
      <SourceProfileForm
        v-if="canManage && !pipelineId && (!schema.fixedUrl || !pipelines.length)"
        :source-id="source.sourceId"
        :schema="schema"
      />
      <p v-else-if="!pipelines.length" class="text-sm text-muted-foreground">No publisher profiles configured.</p>
      <div v-for="pipeline in pipelines" :key="pipeline.id" class="grid min-w-0 gap-3 border-t border-border pt-3">
        <div class="flex flex-wrap items-center justify-between gap-3">
          <component :is="isFlat ? 'h4' : 'h3'" class="min-w-0 wrap-anywhere text-sm font-semibold">
            {{ pipeline.name || source.name }}
          </component>
          <div class="flex flex-wrap items-center gap-2 text-sm">
            <Button
              v-if="session.canWrite('pipelines:run')"
              :variant="ButtonVariant.Outline"
              :is-disabled="!canCaptureProfile(pipeline)"
              :aria-label="`Capture ${pipeline.name || source.name} now`"
              @click="captureProfile(pipeline)"
            >
              Capture now
            </Button>
            <template v-if="canManage">
              <span>Enabled</span>
              <SwitchInput
                :model-value="pipeline.state === PipelineState.Active"
                :is-disabled="pending || !['active', 'paused'].includes(pipeline.state)"
                v-bind="{ 'aria-label': `Enable ${pipeline.name || source.name}` }"
                @update:model-value="(on: boolean) => session.setPipelinePaused(pipeline.id, !on)"
              />
            </template>
          </div>
        </div>
        <SourceProfileForm v-if="canManage" :source-id="source.sourceId" :schema="schema" :pipeline="pipeline" />
        <p class="text-xs text-muted-foreground">Capture now runs once using these saved limits.</p>
        <ConsoleLink
          :to="{ kind: PlaceKind.Pipeline, id: pipeline.id, tab: PipelineTab.Logs }"
          class="text-sm text-primary underline-offset-2 hover:underline"
        >
          View run history
        </ConsoleLink>
      </div>
    </template>
  </component>
</template>
