<script setup lang="ts">
import { FocusRing } from '@wow-two-beta/fe/foundation/styles';
import { ChevronLeft } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import ConsoleLink from './ConsoleLink.vue';
import type { ConsolePlace } from './ScfdConsole';

/**
 * The one back link of a detail page: a chevron and the name of the place it returns to ("Posts of Afisha.uz", "All
 * subjects"), muted above the page header, with a visible focus ring for the keyboard.
 */
defineOptions({ name: 'BackLink' });
defineProps<{
  /** The place the link returns to. */
  to: ConsolePlace;
  /** What the link says; it names the place, never just "Back". */
  label: string;
}>();
</script>

<template>
  <ConsoleLink
    :to="to"
    class="inline-flex w-fit items-center gap-1.5 rounded-sm text-sm text-muted-foreground hover:text-foreground"
    :class="FocusRing.Default"
  >
    <Icon :icon="ChevronLeft" :size="14" />
    {{ label }}
  </ConsoleLink>
</template>
