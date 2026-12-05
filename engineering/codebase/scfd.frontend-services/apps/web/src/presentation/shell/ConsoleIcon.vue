<script lang="ts">
import {
  Ellipsis,
  House,
  Images,
  Layers,
  Layers2,
  LayoutGrid,
  List,
  ListPlus,
  PanelLeft,
  Shapes,
  ShieldCheck,
  UsersRound,
  Workflow,
} from 'lucide-vue-next';

const Icons = {
  home: House,
  sources: Layers2,
  available: ListPlus,
  pipelines: Workflow,
  subjects: Shapes,
  publisher: Layers,
  subscribers: UsersRound,
  access: ShieldCheck,
  media: Images,
  panel: PanelLeft,
  cards: LayoutGrid,
  rows: List,
  more: Ellipsis,
} as const;

export type ConsoleIconName = keyof typeof Icons;
</script>

<script setup lang="ts">
import { Icon } from '@wow-two-beta/fe/foundation/icons';

/** Resolves a console glyph shared by the sidebar and bottom bar. */
defineOptions({ name: 'ConsoleIcon' });
const props = withDefaults(defineProps<{ name: ConsoleIconName; size?: number }>(), { size: 16 });
</script>

<template>
  <Icon :icon="Icons[props.name]" :size="props.size" class="shrink-0" />
</template>
