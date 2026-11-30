<script setup lang="ts">
import { useScfdConsole } from './ScfdConsole';

/** Explains why queued harvests wait when this server runs no harvest worker. */
defineOptions({ name: 'WorkerOffNotice' });
const { localWorkerEnabled } = useScfdConsole();
</script>

<template>
  <div v-if="localWorkerEnabled === false" role="status" class="rounded-xl border border-border bg-card p-4 text-sm">
    <strong>The harvest worker is off on this server.</strong>
    Queued harvests need an active worker to start.
  </div>
</template>
