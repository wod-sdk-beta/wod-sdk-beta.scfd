<script setup lang="ts">
import { RunAddressPanel } from '@wod-sdk-beta/fe-scfd/admin';

/** Composes the shared finder of a run named alone, at `/runs/{id}`, which opens the run's page. */
defineOptions({ name: 'RunAddressPage' });
const props = defineProps<{ runId: string }>();
</script>

<template>
  <RunAddressPanel :run-id="props.runId" />
</template>
