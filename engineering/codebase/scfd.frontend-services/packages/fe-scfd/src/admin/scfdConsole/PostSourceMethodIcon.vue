<script setup lang="ts">
import { Globe, Instagram, MessagesSquare, Send, Store } from 'lucide-vue-next';
import { Icon, type IconAdapter } from '@wow-two-beta/fe/foundation/icons';
import type { ReadMethod } from './PostSourceWords';

/** Identifies the source channel beside its name or type label. */
defineOptions({ name: 'PostSourceMethodIcon' });
const props = withDefaults(defineProps<{ method: ReadMethod; size?: number }>(), { size: 14 });

const Icons: Record<ReadMethod, IconAdapter> = {
  site: Globe,
  telegram: Send,
  instagram: Instagram,
  social: MessagesSquare,
  branch: Store,
};
</script>

<template>
  <Icon :icon="Icons[props.method]" :size="props.size" class="shrink-0" />
</template>
