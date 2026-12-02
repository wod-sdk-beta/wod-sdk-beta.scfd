<script setup lang="ts">
import { SubjectsPanel } from '@wow-two-beta/fe-scfd/admin';

/** Composes the shared subjects panel: search, type and year, or the calendar of the next twelve months. */
defineOptions({ name: 'SubjectsPage' });
</script>

<template>
  <SubjectsPanel />
</template>
