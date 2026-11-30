<script setup lang="ts">
import ConsoleLink from './ConsoleLink.vue';
import type { ConsolePlace } from './ScfdConsole';

/**
 * The one back link of a detail page: a chevron and the name of the place it returns to ("Posts of Afisha.uz", "All
 * entities"), muted above the page header, with a visible focus ring for the keyboard.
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
    class="inline-flex w-fit items-center gap-1.5 rounded-sm text-sm text-muted-foreground hover:text-foreground focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
  >
    <svg
      width="14"
      height="14"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="2.2"
      aria-hidden="true"
    >
      <path d="M15 6l-6 6 6 6" stroke-linecap="round" stroke-linejoin="round" />
    </svg>
    {{ label }}
  </ConsoleLink>
</template>
