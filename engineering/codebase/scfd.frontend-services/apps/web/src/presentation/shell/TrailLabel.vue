<script setup lang="ts">
import { computed } from 'vue';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { PillIcon } from '@wow-two-beta/fe-scfd/admin';
import type { TrailItem } from './ConsoleCrumbs';

/**
 * A crumb's label: its text, or its glyph first and then its text, never the glyph alone. A long label shortens with an
 * ellipsis on one line, so the trail never overflows a 320px bar, and its hover text keeps the full words: a glyph
 * crumb's `title`, else the label itself. A plain crumb whose `title` differs from its label — a stage's pipeline by its
 * initials — shows the title in a tooltip and hands it to screen readers in place of the short label.
 */
defineOptions({ name: 'TrailLabel' });
const props = defineProps<{ item: TrailItem }>();

/** The full words behind a plain crumb's short label, or nothing when the label is already the full name. @internal */
const fullName = computed(() =>
  !props.item.glyph && props.item.title && props.item.title !== String(props.item.label) ? props.item.title : '',
);
</script>

<template>
  <span
    v-if="props.item.glyph"
    class="trail-glyph inline-flex max-w-full min-w-0 items-center gap-1.5 align-middle"
    :title="props.item.title ?? String(props.item.label)"
  >
    <PillIcon :name="props.item.glyph" :size="15" />
    <span class="min-w-0 truncate">{{ props.item.label }}</span>
  </span>
  <Tooltip v-else-if="fullName" :content="fullName" :open-delay="150">
    <span class="trail-initials">
      <span aria-hidden="true">{{ props.item.label }}</span>
      <span class="sr-only">{{ fullName }}</span>
    </span>
  </Tooltip>
  <span v-else class="inline-block max-w-full truncate align-bottom" :title="String(props.item.label)">
    {{ props.item.label }}
  </span>
</template>
