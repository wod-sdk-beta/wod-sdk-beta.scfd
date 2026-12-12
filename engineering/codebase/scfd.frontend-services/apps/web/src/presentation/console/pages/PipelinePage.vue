<script setup lang="ts">
import { PipelinePanel, type PipelineTab } from '@wod-sdk-beta/fe-scfd/admin';
import type { PipelineStageKind } from '@wod-sdk-beta/fe-scfd/contracts';

defineProps<{ pipelineId: string; tab: PipelineTab; stage?: PipelineStageKind; runId?: string }>();
</script>

<template>
  <PipelinePanel
    :key="`${pipelineId}:${stage ?? ''}`"
    :pipeline-id="pipelineId"
    :tab="tab"
    v-bind="{ ...(stage ? { stage } : {}), ...(runId ? { runId } : {}) }"
  />
</template>
