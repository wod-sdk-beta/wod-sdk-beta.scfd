<script setup lang="ts">
import { Glyphs, type GlyphName } from './PostGlyphs';

/** A line glyph at the start of a pill; decorative, as the pill's text names what it shows. */
defineOptions({ name: 'PillIcon' });
const props = withDefaults(defineProps<{ name: GlyphName | 'group'; size?: number }>(), { size: 13 });
const sourceGroupGlyph = 'M8 3h8v6H8zM2 15h8v6H2zM14 15h8v6h-8zM12 9v3M6 15v-3h12v3';
</script>

<template>
  <svg
    :width="props.size"
    :height="props.size"
    viewBox="0 0 24 24"
    class="shrink-0"
    fill="none"
    stroke="currentColor"
    stroke-width="2.1"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
  >
    <path :d="props.name === 'group' ? sourceGroupGlyph : Glyphs[props.name]" />
  </svg>
</template>
