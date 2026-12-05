<script setup lang="ts">
import { InertPill } from '@wow-two-beta/fe/presentation/display';
import { computed } from 'vue';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import NewPostsBars from './NewPostsBars.vue';
import PostSourceIcon from './PostSourceIcon.vue';
import PillIcon from './PillIcon.vue';
import { postSourceTypeLabel } from './PostSourcePresentation';
import {
  publisherFamiliesOf,
  publisherCollectionState,
  publisherTrendOf,
  type GalleryPublisher,
} from './PostPublishers';
import { plural } from './PostSourceWords';
import { Glyph } from './PostGlyphs';
import { Size } from '@wow-two-beta/fe/foundation/styles';

/**
 * A publisher at a glance above the sources, as Wheelhouse draws a workspace: its name and source count, its
 * description, how its sources are read, one pill for what their last collections found and their 14-day chart. The whole
 * card is one button that scrolls to the publisher's sources below; a publisher has no page of its own.
 */
defineOptions({ name: 'PostPublisherTile' });
const props = defineProps<{ publisher: GalleryPublisher; matchingCount?: number }>();
const emit = defineEmits<{ open: [] }>();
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
        <Tooltip :content="`Show the sources of ${props.publisher.name}`" :open-delay="200">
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
            ? plural(props.publisher.sources.length, 'source')
            : `${props.matchingCount} of ${plural(props.publisher.sources.length, 'source')} match`
        }}
      </span>
    </div>
    <p class="line-clamp-2 min-h-[2lh] text-sm text-muted-foreground">
      {{ props.publisher.description ?? 'No description yet.' }}
    </p>
    <ul class="flex min-h-7 flex-wrap items-center gap-1.5" aria-label="How its sources are read">
      <li
        v-for="family in publisherFamiliesOf(props.publisher.sources)"
        :key="family"
        class="inline-flex items-center gap-1 text-xs text-muted-foreground"
      >
        <PostSourceIcon :family="family" :size="Size.Sm" decorative />
        {{ postSourceTypeLabel(family) }}
      </li>
    </ul>
    <div class="mt-auto flex min-w-0 flex-wrap items-end justify-between gap-x-3 gap-y-2 pt-1">
      <InertPill :variant="pill.tone" v-bind="{ 'data-pill': 'publisher-collection' }">{{ pill.text }}</InertPill>
      <span class="ms-auto flex min-w-12 max-w-36 flex-1 justify-end">
        <NewPostsBars :values="trend" fill />
      </span>
    </div>
    <p v-if="props.matchingCount !== undefined" class="text-xs text-muted-foreground">
      Activity for all available sources of this publisher
    </p>
  </article>
</template>
