<script setup lang="ts">
import { SubjectPanel } from '@wow-two-beta/fe-scfd/admin';

/** Composes the shared subject page for one subject, at `/subjects/{id}`. */
defineOptions({ name: 'SubjectPage' });
const props = defineProps<{ subjectId: string }>();
</script>

<template>
  <SubjectPanel :subject-id="props.subjectId" />
</template>
