<script setup lang="ts">
import { TooltipLineToneClass, type TooltipLine } from './TooltipLine';

/** A stacked tooltip's body, one fact per line in its tone; it goes in the tooltip's `content` slot. */
defineOptions({ name: 'TooltipLines' });
const props = defineProps<{ lines: readonly TooltipLine[] }>();
</script>

<template>
  <span
    v-for="(line, index) in props.lines"
    :key="index"
    class="block"
    :class="line.tone && TooltipLineToneClass[line.tone]"
    v-bind="{ 'data-tooltip-line': line.tone ?? '' }"
  >
    {{ line.text }}
  </span>
</template>
