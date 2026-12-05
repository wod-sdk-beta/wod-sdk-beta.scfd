<script setup lang="ts">
import { RunAuditPanel } from '@wow-two-beta/fe-scfd/admin';

const props = defineProps<{ postSourceId: string; runId: string }>();
</script>

<template>
  <RunAuditPanel :post-source-id="props.postSourceId" :run-id="props.runId" />
</template>
