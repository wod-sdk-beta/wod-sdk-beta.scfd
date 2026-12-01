<script setup lang="ts">
import { computed } from 'vue';
import { Breadcrumb } from '@wow-two-beta/fe/presentation/nav';
import type { TrailItem } from './ConsoleCrumbs';
import TrailLabel from './TrailLabel.vue';

/**
 * The console's top-bar trail: the breadcrumb on a tablet or desktop, and a short trail on a phone — by the served
 * device class, so a landscape phone gets the short one too. Both stay in the DOM and the `phone:` / `not-phone:`
 * variants switch them: before the class is set the breadcrumb shows. A crumb may lead with a glyph (`TrailItem`),
 * drawn through the breadcrumb's `label` slot. The phone trail (`phoneTrailOf`) is drawn as glyph crumbs on one line,
 * the earlier ones trimming first and keeping their glyph, when any of its items has a glyph; otherwise as the page's
 * one plain title. A plain left click on a same-origin link goes through the router, as the frame's own trail does.
 */
defineOptions({ name: 'ConsoleTrail' });
const props = defineProps<{
  crumbs: readonly TrailItem[];
  /** The phone's short trail; empty shows nothing. */
  phoneCrumbs: readonly TrailItem[];
}>();
const emit = defineEmits<{ navigate: [href: string] }>();

/** Whether the phone draws its trail as glyph crumbs rather than one plain title. @internal */
const hasPhoneGlyphs = computed(() => props.phoneCrumbs.some((item) => item.glyph));
/** The phone's plain title: its one item's label. @internal */
const phoneTitle = computed(() => String(props.phoneCrumbs[props.phoneCrumbs.length - 1]?.label ?? ''));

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
  <nav v-if="hasPhoneGlyphs" aria-label="Breadcrumb" class="min-w-0 flex-1 not-phone:hidden" @click="onClick">
    <ol class="flex min-w-0 items-center gap-1.5 text-sm font-semibold">
      <template v-for="(item, index) in phoneCrumbs" :key="item.href ?? `${index}-${item.label}`">
        <li v-if="index > 0" aria-hidden="true" class="shrink-0 text-muted-foreground">
          <svg
            width="14"
            height="14"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            stroke-linejoin="round"
            class="block"
          >
            <path d="m9 18 6-6-6-6" />
          </svg>
        </li>
        <li v-if="index < phoneCrumbs.length - 1" class="min-w-12 shrink-[3] text-muted-foreground">
          <a v-if="item.href" :href="item.href" class="block min-w-0 truncate hover:text-foreground">
            <TrailLabel :item="item" />
          </a>
          <span v-else class="block min-w-0 truncate"><TrailLabel :item="item" /></span>
        </li>
        <li v-else class="min-w-0 shrink text-foreground">
          <span aria-current="page" class="block min-w-0 truncate"><TrailLabel :item="item" /></span>
        </li>
      </template>
    </ol>
  </nav>
  <p v-else class="min-w-0 flex-1 truncate text-sm font-semibold not-phone:hidden" :title="phoneTitle">
    {{ phoneTitle }}
  </p>
</template>
