<script setup lang="ts">
import { PillIcon } from '@wow-two-beta/fe-harvest/admin';
import type { TrailItem } from './ConsoleCrumbs';

/**
 * A crumb's label: its text, or its glyph first and then its text, never the glyph alone. A glyph crumb carries the
 * item's `title` as its hover text.
 */
defineOptions({ name: 'TrailLabel' });
const props = defineProps<{ item: TrailItem }>();
</script>

<template>
  <span
    v-if="props.item.glyph"
    class="trail-glyph inline-flex max-w-full min-w-0 items-center gap-1.5 align-middle"
    :title="props.item.title"
  >
    <PillIcon :name="props.item.glyph" :size="15" />
    <span class="min-w-0 truncate">{{ props.item.label }}</span>
  </span>
  <template v-else>{{ props.item.label }}</template>
</template>
