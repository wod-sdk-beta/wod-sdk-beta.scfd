<script setup lang="ts">
import { Plug } from 'lucide-vue-next';

/** A plug crossed out with a transparent gap on either side of the slash. */
defineOptions({ name: 'SlashedPlugIcon' });
defineProps<{ size: number }>();
</script>

<template>
  <span
    class="relative inline-flex after:absolute after:top-1/2 after:left-1/2 after:h-[10%] after:w-[110%] after:-translate-x-1/2 after:-translate-y-1/2 after:rotate-45 after:rounded-full after:bg-current"
    aria-hidden="true"
  >
    <Plug
      :size="size"
      class="rotate-45 [mask-image:linear-gradient(black_40%,transparent_40%_60%,black_60%)]"
      fill="currentColor"
      aria-hidden="true"
    />
  </span>
</template>
