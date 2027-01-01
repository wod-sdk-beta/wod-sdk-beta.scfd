<script setup lang="ts">
import { InertPill } from '@wod-sdk-beta/fe/presentation/display';
import { computed } from 'vue';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { SharedTexts } from './texts/shared/SharedTexts';
import { SourcesTexts } from './texts/sources/SourcesTexts';
import NewPostsBars from './NewPostsBars.vue';
import ContentSourceIcon from './ContentSourceIcon.vue';
import PillIcon from './PillIcon.vue';
import { platformInstanceTypeLabel } from './ContentSourcePresentation';
import {
  publisherPlatformInstanceTypesOf,
  publisherCollectionState,
  publisherTrendOf,
  type GalleryPublisher,
} from './ContentPublishers';
import { Glyph } from './PostGlyphs';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';

/** A publisher at a glance above the sources; the whole card scrolls to its sources below. */
defineOptions({ name: 'ContentPublisherTile' });
const props = defineProps<{ publisher: GalleryPublisher; matchingCount?: number }>();
const emit = defineEmits<{ open: [] }>();
const texts = SourcesTexts.publishers;
const counts = SharedTexts.counts;
const pill = computed(() => publisherCollectionState(props.publisher.sources));
const trend = computed(() => publisherTrendOf(props.publisher.sources));
</script>

<template>
  <article
    class="relative flex min-w-0 flex-col gap-2 rounded-2xl border border-border bg-card p-4 transition-[border-color,box-shadow] duration-150 hover:border-primary/40 hover:shadow-sm has-[button:focus-visible]:outline-2 has-[button:focus-visible]:outline-offset-2 has-[button:focus-visible]:outline-ring motion-reduce:transition-none"
    :aria-label="props.publisher.name"
  >
    <div class="flex min-w-0 items-baseline gap-2">
      <h3 class="min-w-0 flex-1 truncate text-sm font-semibold">
        <Tooltip :content="texts.showSources(props.publisher.name)" :open-delay="200">
          <button
            type="button"
            class="inline-flex max-w-full items-center gap-1.5 outline-none after:absolute after:inset-0 after:rounded-2xl after:content-['']"
            :aria-controls="props.publisher.elementId"
            @click="emit('open')"
          >
            <PillIcon :name="Glyph.Publisher" />
            <span class="truncate">{{ props.publisher.name }}</span>
          </button>
        </Tooltip>
      </h3>
      <span class="shrink-0 text-xs tabular-nums text-muted-foreground">
        {{
          props.matchingCount === undefined
            ? counts.sources(props.publisher.sources.length)
            : texts.matching(props.matchingCount, props.publisher.sources.length)
        }}
      </span>
    </div>
    <p class="line-clamp-2 min-h-[2lh] text-sm text-muted-foreground">
      {{ props.publisher.description }}
    </p>
    <ul class="flex min-h-7 flex-wrap items-center gap-1.5" :aria-label="texts.readWays">
      <li
        v-for="platformInstanceType in publisherPlatformInstanceTypesOf(props.publisher.sources)"
        :key="platformInstanceType"
        class="inline-flex items-center gap-1 text-xs text-muted-foreground"
      >
        <ContentSourceIcon :platform-instance-type="platformInstanceType" :size="Size.Sm" decorative />
        {{ platformInstanceTypeLabel(platformInstanceType) }}
      </li>
    </ul>
    <div class="mt-auto flex min-w-0 flex-wrap items-end justify-between gap-x-3 gap-y-2 pt-1">
      <InertPill :variant="pill.tone" v-bind="{ 'data-pill': 'publisher-collection' }">{{ pill.text }}</InertPill>
      <span class="ms-auto flex min-w-12 max-w-36 flex-1 justify-end">
        <NewPostsBars :values="trend" fill />
      </span>
    </div>
    <p v-if="props.matchingCount !== undefined" class="text-xs text-muted-foreground">
      {{ texts.allActivity }}
    </p>
  </article>
</template>
