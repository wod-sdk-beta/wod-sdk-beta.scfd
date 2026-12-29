<script setup lang="ts">
import { PipelinePanel, type PipelineTab } from '@wod-sdk-beta/fe-scfd/admin';
import type { PipelineStageKind } from '@wod-sdk-beta/fe-scfd/contracts';

defineProps<{
  pipelineId: string;
  tab?: PipelineTab;
  stage?: PipelineStageKind;
  runId?: string;
  canvasRuns: readonly string[];
}>();
</script>

<template>
  <PipelinePanel
    :key="`${pipelineId}:${stage ?? ''}`"
    :pipeline-id="pipelineId"
    :canvas-runs="canvasRuns"
    v-bind="{ ...(tab ? { tab } : {}), ...(stage ? { stage } : {}), ...(runId ? { runId } : {}) }"
  />
</template>
