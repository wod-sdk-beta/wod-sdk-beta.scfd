<script setup lang="ts">
import { computed } from 'vue';
import { ArrowUpRight, Unlink } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { CoarseHitArea } from '@wod-sdk-beta/fe/foundation/styles';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { OverMediaStyle } from '../../to-extract/presentation/display/overMedia';
import { consoleTexts } from './ConsoleLanguage';

/** The round glass button over a post's photo that opens the post at its source in a new tab. */
defineOptions({ name: 'OpenOriginalButton', inheritAttrs: false });
const props = defineProps<{
  /** The original's safe web address; omitted when the post has no usable link. */
  href?: string;
  /** The link's accessible name, such as `Open the original of {title}`. */
  label: string;
  /** The last check could not confirm the post is still at its source. */
  suspect?: boolean;
  /** Why there is no link out, shown in its place: `Removed from the source`. Omitted, nothing is drawn. */
  unavailable?: string;
}>();

const tip = computed(() => {
  const { original } = consoleTexts().posts;
  return props.suspect ? original.suspect : original.open;
});
</script>

<template>
  <Tooltip v-if="props.href" :content="tip" :open-delay="200">
    <a
      :href="props.href"
      target="_blank"
      rel="noopener noreferrer"
      class="inline-flex size-8 items-center justify-center rounded-full transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-white"
      :class="[OverMediaStyle.Control, CoarseHitArea.After]"
      :aria-label="props.label"
      v-bind="{ ...$attrs, 'data-open-original': 'link' }"
    >
      <Icon :icon="ArrowUpRight" :size="16" />
    </a>
  </Tooltip>
  <Tooltip v-else-if="props.unavailable" :content="props.unavailable" :open-delay="200">
    <span
      class="inline-flex size-8 items-center justify-center rounded-full"
      :class="[OverMediaStyle.Missing, CoarseHitArea.After]"
      role="img"
      tabindex="0"
      :aria-label="props.unavailable"
      v-bind="{ ...$attrs, 'data-open-original': 'unavailable' }"
    >
      <Icon :icon="Unlink" :size="16" />
    </span>
  </Tooltip>
</template>
