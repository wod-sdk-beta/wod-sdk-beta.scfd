<script setup lang="ts">
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { Glyphs, type GlyphName } from './PostGlyphs';

/**
 * A line glyph at the start of a pill; decorative, as the pill's text names what it shows. It draws the glyph's
 * `lucide-vue-next` component through the SDK `Icon`, so it takes the one icon stroke like every other icon.
 */
defineOptions({ name: 'PillIcon' });
const props = withDefaults(defineProps<{ name: GlyphName; size?: number }>(), { size: 13 });
</script>

<template>
  <Icon :icon="Glyphs[props.name]" :size="props.size" />
</template>
