<script setup lang="ts">
import { Breadcrumb } from '@wow-two-beta/fe/presentation/nav';
import type { TrailItem } from './ConsoleCrumbs';
import TrailLabel from './TrailLabel.vue';

/**
 * The console's top-bar trail: the breadcrumb on a tablet or desktop, and the page's one-line title on a phone — by the
 * served device class, so a landscape phone gets the title too. Both stay in the DOM and the `phone:` / `not-phone:`
 * variants switch them: before the class is set the breadcrumb shows. A crumb may lead with a glyph (`TrailItem`),
 * drawn through the breadcrumb's `label` slot; the phone title is the page's own text, never a glyph. A plain left
 * click on a same-origin link goes through the router, as the frame's own trail does.
 */
defineOptions({ name: 'ConsoleTrail' });
defineProps<{
  crumbs: readonly TrailItem[];
  /** The phone's title; empty shows nothing. */
  phoneTitle: string;
}>();
const emit = defineEmits<{ navigate: [href: string] }>();

/** Hands a plain left click on a same-origin link to the router. @internal */
function onClick(event: MouseEvent): void {
  if (event.defaultPrevented || event.button !== 0) return;
  if (event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
  const href = (event.target as Element | null)?.closest?.('a')?.getAttribute('href');
  if (!href || !href.startsWith('/') || href.startsWith('//')) return;
  event.preventDefault();
  emit('navigate', href);
}
</script>

<template>
  <Breadcrumb v-if="crumbs.length > 0" :items="crumbs" is-single-line class="phone:hidden flex-1" @click="onClick">
    <template #label="{ item, index }"><TrailLabel :item="crumbs[index] ?? item" /></template>
  </Breadcrumb>
  <span v-else class="phone:hidden flex-1"></span>
  <p class="min-w-0 flex-1 truncate text-[15px] font-semibold not-phone:hidden">{{ phoneTitle }}</p>
</template>
