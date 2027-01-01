<script setup lang="ts">
import { computed, onScopeDispose, watch } from 'vue';
import { EmptyState } from '@wod-sdk-beta/fe/presentation/display';
import { type RunModel, ScfdScopeConstants } from '../../contracts';
import BackLink from './BackLink.vue';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { RunsTexts } from './texts/runs/RunsTexts';
import { createLatestRead, createReadSlot, timed } from './ConsoleRead';
import { PlaceKind } from './PlaceKind';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';
import { useScfdConsole } from './ScfdConsole';

/** The address that names a run alone: finds the run and opens its page in its pipeline, or says there is none. */
defineOptions({ name: 'RunAddressPanel' });
const props = defineProps<{ runId: string }>();
const session = useScfdConsole();
const texts = RunsTexts.audit;
const client = computed(() => session.client.value?.pipelineStages);
const canRead = computed(() => session.can(ScfdScopeConstants.pipelinesRead));
const { state, land, reset } = createReadSlot<RunModel | undefined>(undefined, { canBeMissing: true });

const read = createLatestRead(async (signal) => {
  reset();
  const api = client.value;
  if (!api || !canRead.value) return;
  const answer = await land(signal, () => api.run(props.runId, timed(signal)));
  if (signal.aborted || !answer.ok) return;
  const { id, pipelineId } = answer.value!;
  // Back from the run's page must not come here, which would open it again.
  session.navigation.value?.go({ kind: PlaceKind.Pipeline, id: pipelineId, run: id }, { isReplacing: true });
});
watch([client, canRead, () => props.runId], read.start, { immediate: true });
onScopeDispose(read.cancel);
</script>

<template>
  <section class="grid min-w-0 gap-5" :aria-label="PipelinesTexts.canvasRuns.run">
    <BackLink :to="{ kind: PlaceKind.Pipelines }" :label="PipelinesTexts.title" />
    <h1 class="text-2xl font-semibold tracking-tight">{{ PipelinesTexts.canvasRuns.run }}</h1>
    <p v-if="!canRead" class="text-sm text-muted-foreground">{{ PipelinesTexts.noAccess }}</p>
    <div v-else-if="state === ReadState.Missing" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState :title="texts.notFound" :description="texts.notFoundNote" />
    </div>
    <ReadFailure
      v-else-if="state === ReadState.Unavailable"
      :what="texts.read.audit"
      :state="state"
      :retry="read.start"
    />
    <p v-else class="text-sm text-muted-foreground" role="status">{{ texts.loading }}</p>
  </section>
</template>
