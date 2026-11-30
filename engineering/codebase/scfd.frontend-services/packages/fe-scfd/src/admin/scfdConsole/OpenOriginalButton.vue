<script setup lang="ts">
import { computed } from 'vue';
import { ArrowUpRight, Unlink } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wow-two-beta/fe/foundation/styles';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';

/**
 * The round glass button over a post's photo that opens the post at its source, in a new tab. With a safe web address
 * it is a link whose tooltip reads `Open the original`, and adds that the last check could not confirm the post when it
 * is `suspect`. With none, and the words saying why in `unavailable`, it is a dashed, dimmed mark with that reason as
 * its tooltip and accessible name; with neither it draws nothing. The caller places it: class, such as `absolute top-3
 * right-3`, falls through to the control itself. It reaches 44px on a coarse pointer.
 */
defineOptions({ name: 'OpenOriginalButton', inheritAttrs: false });
const props = defineProps<{
  /** The original's safe web address; omitted when the post has no usable link. */
  href?: string;
  /** The link's accessible name, such as `Open the original of {title}`. */
  label: string;
  /** The last check could not confirm the post is still at its source. */
  suspect?: boolean;
  /** Why there is no link out, shown in its place: `Removed from the source`. Omitted, nothing is drawn without a link. */
  unavailable?: string;
}>();

const SuspectWords = 'Open the original — the last check could not confirm it is still there';
const tip = computed(() => (props.suspect ? SuspectWords : 'Open the original'));
</script>

<template>
  <Tooltip v-if="props.href" :content="tip" :open-delay="200">
    <a
      :href="props.href"
      target="_blank"
      rel="noopener noreferrer"
      class="inline-flex size-8 items-center justify-center rounded-full border border-white/20 bg-black/35 text-white backdrop-blur-md transition-colors hover:bg-black/55 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-white"
      :class="CoarseHitArea.After"
      :aria-label="props.label"
      v-bind="{ ...$attrs, 'data-open-original': 'link' }"
    >
      <Icon :icon="ArrowUpRight" :size="16" />
    </a>
  </Tooltip>
  <Tooltip v-else-if="props.unavailable" :content="props.unavailable" :open-delay="200">
    <span
      class="inline-flex size-8 items-center justify-center rounded-full border border-dashed border-white/30 bg-black/25 text-white/60 backdrop-blur-md"
      :class="CoarseHitArea.After"
      role="img"
      tabindex="0"
      :aria-label="props.unavailable"
      v-bind="{ ...$attrs, 'data-open-original': 'unavailable' }"
    >
      <Icon :icon="Unlink" :size="16" />
    </span>
  </Tooltip>
</template>
