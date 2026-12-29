<script setup lang="ts">
import { ChevronDown } from 'lucide-vue-next';
import { computed } from 'vue';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { CoarseHitArea, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import type { ContentSourceOverviewModel } from '../../contracts';
import { consoleTexts } from './ConsoleLanguage';
import ContentSourceCard from './ContentSourceCard.vue';
import ContentSourceRow from './ContentSourceRow.vue';
import type { GalleryPublisher } from './ContentPublishers';
import { GalleryView } from './ContentSourceWords';

/** A publisher's sources under a minimal separator, as a grid of cards or one bordered list of rows. */
defineOptions({ name: 'ContentPublisherSection' });
const props = defineProps<{
  publisher: GalleryPublisher;
  /** The sources the search and filter keep, in the publisher's order. */
  sources: readonly ContentSourceOverviewModel[];
  view: GalleryView;
  isExpanded: boolean;
  /** Draws the sources with no separator and no fold, for a lone `Other` section. */
  isBare?: boolean;
  trendMax?: number;
}>();
const emit = defineEmits<{ toggle: [] }>();
const texts = computed(() => consoleTexts().sources.publishers);
const counts = computed(() => consoleTexts().shared.counts);
</script>

<template>
  <section
    :id="props.publisher.elementId"
    :aria-labelledby="`${props.publisher.elementId}-title`"
    class="min-w-0 scroll-mt-4"
  >
    <h3 v-if="props.isBare" :id="`${props.publisher.elementId}-title`" tabindex="-1" class="sr-only">
      {{ props.publisher.name }}
    </h3>
    <header v-if="!props.isBare" class="mb-3 flex min-w-0 items-center gap-2">
      <button
        type="button"
        class="relative -ms-1.5 inline-flex min-w-0 items-center gap-2 rounded-md px-1.5 py-1 text-start hover:bg-muted/60"
        :class="[CoarseHitArea.After, FocusRing.Flush]"
        :aria-expanded="props.isExpanded"
        :aria-controls="`${props.publisher.elementId}-list`"
        @click="emit('toggle')"
      >
        <Icon
          :icon="ChevronDown"
          :size="14"
          class="text-muted-foreground transition-transform duration-150 motion-reduce:transition-none"
          :class="props.isExpanded ? '' : '-rotate-90'"
        />
        <h3 :id="`${props.publisher.elementId}-title`" tabindex="-1" class="truncate text-lg font-semibold">
          {{ props.publisher.name }}
        </h3>
        <span class="shrink-0 text-sm tabular-nums text-muted-foreground">
          {{ counts.sources(props.sources.length) }}
        </span>
      </button>
      <span class="h-px min-w-6 flex-1 bg-border" aria-hidden="true"></span>
    </header>
    <div v-show="props.isBare || props.isExpanded" :id="`${props.publisher.elementId}-list`">
      <p
        v-if="!props.sources.length"
        class="rounded-2xl border border-dashed border-border p-4 text-sm text-muted-foreground"
      >
        {{ texts.empty }}
      </p>
      <ul
        v-else-if="props.view === GalleryView.Rows"
        class="overflow-hidden rounded-2xl border border-border bg-card"
        :aria-label="props.publisher.name"
      >
        <ContentSourceRow
          v-for="source in props.sources"
          :key="source.contentSourceId"
          :source="source"
          :trend-max="props.trendMax"
        />
      </ul>
      <ul v-else class="grid gap-3 md:grid-cols-2 xl:grid-cols-3" :aria-label="props.publisher.name">
        <li v-for="source in props.sources" :key="source.contentSourceId" class="flex min-w-0">
          <ContentSourceCard class="flex-1" :source="source" :trend-max="props.trendMax" />
        </li>
      </ul>
    </div>
  </section>
</template>
