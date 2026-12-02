<script setup lang="ts">
import { computed } from 'vue';
import { Calendar, MapPin } from 'lucide-vue-next';
import { MapLinks } from '@wow-two-beta/fe/domain/maps';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { InertPill } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import type { SourceListingSummary, SourceOverviewModel, SourceProcessedPostModel } from '../../contracts';
import { eventKindIconOf } from './EventKindIcons';
import PillIcon from './PillIcon.vue';
import ProcessedPostHeader from './ProcessedPostHeader.vue';
import type { GlyphName } from './PostGlyphs';
import { eventLines, unsureFlags } from './ProcessedWords';

/**
 * Opens the processed detail from the whole card. Listings show property facts on the cover, and other posts show
 * their title and extraction summary. The details page carries the post's tags and evidence.
 */
defineOptions({ name: 'ProcessedPostCard' });
const props = defineProps<{
  source: Pick<SourceOverviewModel, 'sourceId' | 'family' | 'faviconUrl'>;
  post: SourceProcessedPostModel;
}>();

const tags = computed(() => props.post.tags);
const extraction = computed(() => props.post.extraction);
const formatIcon = computed(() => eventKindIconOf(extraction.value?.event?.format));
const flags = computed(() => unsureFlags(tags.value, extraction.value));
const flagNames = computed(() => flags.value.map((flag) => flag.field).join(', '));
const listing = computed<SourceListingSummary | undefined>(() => {
  const value = extraction.value?.status === 'done' ? extraction.value.listing : undefined;
  if (!value && tags.value.entityType !== 'listing' && props.post.kind !== 'listing') return undefined;
  return {
    propertyKind: value?.propertyKind,
    space: value?.space,
    transaction: value?.offerType,
    price: value?.price,
    period: value?.price?.label,
    rooms: value?.rooms,
    totalAreaM2: value?.areaM2,
    floor: value?.floor,
    buildingFloors: value?.buildingFloors,
    district: value?.district,
    city: value?.city,
    availableFrom: value?.availableFrom,
  };
});
const summary = computed(() => {
  const value = extraction.value;
  if (!value || value.status !== 'done') return [];
  if (value.event) return eventLines(value.event);
  return [];
});
const place = computed(() => ({ kind: 'source', id: props.source.sourceId, processed: props.post.postId }) as const);
const extractionLabel = computed(() =>
  extraction.value?.useCase === 'extract-listing' ? 'Listing extraction' : 'Event extraction',
);

/** The glyph in front of each summary line; a place uses the map pin. */
const LineGlyphs: Record<string, GlyphName | 'place'> = {
  name: 'event',
  place: 'place',
  terms: 'offer',
  languages: 'language',
  offer: 'offer',
  unit: 'all',
};
</script>

<template>
  <article
    class="isolate flex min-w-0 flex-col overflow-hidden rounded-2xl border border-border bg-card hover:border-primary/40 has-[a[data-processed-link]:focus-visible]:outline-2 has-[a[data-processed-link]:focus-visible]:outline-offset-2 has-[a[data-processed-link]:focus-visible]:outline-ring"
  >
    <ProcessedPostHeader :source="props.source" :post="props.post" :to="place" :listing="listing">
      <template v-if="listing" #listingStatus>
        <li v-if="extraction && extraction.status !== 'done'" class="flex">
          <Tooltip :content="extraction.error ?? extraction.status" :open-delay="150">
            <InertPill variant="glass" size="md" class="shrink-0" v-bind="{ tabindex: 0 }">
              {{ extraction.status }}
            </InertPill>
          </Tooltip>
        </li>
        <li v-else-if="flags.length" class="flex">
          <Tooltip :content="flagNames" :open-delay="150">
            <InertPill
              variant="glass"
              size="md"
              class="shrink-0"
              v-bind="{ tabindex: 0, 'aria-label': `${flags.length} unsure: ${flagNames}` }"
            >
              ? {{ flags.length }}
            </InertPill>
          </Tooltip>
        </li>
      </template>
    </ProcessedPostHeader>

    <section
      v-if="
        !listing && extraction && (extraction.role || extraction.status !== 'done' || flags.length || summary.length)
      "
      class="m-4 grid gap-1.5 rounded-xl bg-muted/50 px-3 py-2.5 text-xs"
      :aria-label="extractionLabel"
    >
      <p
        v-if="extraction.role || extraction.status !== 'done' || flags.length"
        class="flex flex-wrap items-center gap-x-1.5 gap-y-1 text-xs font-semibold text-muted-foreground"
      >
        <span v-if="extraction.role">{{ extraction.role }}</span>
        <template v-if="extraction.status !== 'done'">
          <InertPill variant="warning" size="md" is-outlined class="shrink-0">
            {{ extraction.status.toLowerCase() }}
          </InertPill>
          <span v-if="extraction.error" class="font-normal">{{ extraction.error }}</span>
        </template>
        <Tooltip v-if="flags.length" :open-delay="150" placement="top-end">
          <InertPill
            variant="warning"
            size="md"
            is-outlined
            class="relative z-10 ms-auto shrink-0"
            v-bind="{ tabindex: 0, role: 'img', 'aria-label': `${flags.length} unsure: ${flagNames}` }"
          >
            ? {{ flags.length }} unsure
          </InertPill>
          <template #content>
            <span class="grid max-w-72 gap-1 text-xs leading-4">
              <span v-for="flag in flags" :key="flag.field" class="grid">
                <span class="font-semibold">{{ flag.field }}</span>
                <span>
                  {{ flag.reason }}
                  <template v-if="flag.proposed">→ {{ flag.proposed }}</template>
                </span>
              </span>
            </span>
          </template>
        </Tooltip>
      </p>
      <p
        v-for="line in summary"
        :key="line.key"
        class="flex min-w-0 items-center gap-1.5"
        v-bind="{ 'data-line': line.key }"
      >
        <span class="inline-flex min-w-0 items-center gap-1.5">
          <Icon
            v-if="line.key === 'terms' && formatIcon"
            :icon="formatIcon"
            :size="13"
            class="shrink-0 text-muted-foreground"
          />
          <Icon v-else-if="line.key === 'dates'" :icon="Calendar" :size="12" class="shrink-0 text-muted-foreground" />
          <Icon
            v-else-if="LineGlyphs[line.key] === 'place'"
            :icon="MapPin"
            :size="13"
            class="shrink-0 text-muted-foreground"
          />
          <PillIcon
            v-else-if="LineGlyphs[line.key]"
            :name="LineGlyphs[line.key] as GlyphName"
            class="text-muted-foreground"
          />
          <span
            class="min-w-0"
            :class="line.key === 'dates' || line.key === 'languages' ? 'break-words' : 'truncate'"
            :title="line.text"
          >
            {{ line.text }}
          </span>
        </span>
        <MapLinks v-if="line.key === 'place'" :query="line.text" class="shrink-0" />
      </p>
    </section>
  </article>
</template>
