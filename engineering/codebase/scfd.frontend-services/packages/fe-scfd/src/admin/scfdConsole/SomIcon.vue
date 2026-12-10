<script setup lang="ts">
/** The Uzbek so'm, an S crossed by one horizontal bar, on Lucide's 24-unit grid with the icon adapter's shape. */
defineOptions({ name: 'SomIcon' });
const props = withDefaults(defineProps<{ size?: number }>(), { size: 24 });
</script>

<template>
  <svg
    :width="props.size"
    :height="props.size"
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="2"
    stroke-linecap="round"
    stroke-linejoin="round"
    v-bind="{ 'data-som-glyph': '' }"
  >
    <path d="M17 5H9.5a3.5 3.5 0 0 0 0 7h5a3.5 3.5 0 0 1 0 7H6" />
    <path d="M4 12h16" />
  </svg>
</template>
