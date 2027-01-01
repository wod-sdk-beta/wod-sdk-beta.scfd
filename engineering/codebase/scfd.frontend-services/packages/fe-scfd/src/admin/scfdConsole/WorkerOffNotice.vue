<script setup lang="ts">
import { SharedTexts } from './texts/shared/SharedTexts';
import { useScfdConsole } from './ScfdConsole';

/** Explains why queued collections wait when this server runs no SCFD worker. */
defineOptions({ name: 'WorkerOffNotice' });
const { localWorkerEnabled } = useScfdConsole();
</script>

<template>
  <div v-if="localWorkerEnabled === false" role="status" class="rounded-xl border border-border bg-card p-4 text-sm">
    <strong>{{ SharedTexts.workerOff }}</strong>
    {{ SharedTexts.workerOffEffect }}
  </div>
</template>
