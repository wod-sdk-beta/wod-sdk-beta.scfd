<script setup lang="ts">
import { RunAuditPanel } from '@wod-sdk-beta/fe-scfd/admin';

const props = defineProps<{ contentSourceId: string; runId: string }>();
</script>

<template>
  <RunAuditPanel :content-source-id="props.contentSourceId" :run-id="props.runId" />
</template>
