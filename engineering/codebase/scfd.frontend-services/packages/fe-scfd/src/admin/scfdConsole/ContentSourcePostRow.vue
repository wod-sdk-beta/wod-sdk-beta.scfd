<script setup lang="ts">
import { computed } from 'vue';
import { MapPin } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { InertPill, InertPillVariant, MetaInlineItem, MetaInlineItemTone } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type ContentSourceOverviewModel,
  type ContentSourcePostModel,
  EventTimingType,
  PostStatus,
} from '../../contracts';
import { consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import { ContentSourceTab } from './ContentSourceTab';
import { contentSourcePostPlace } from './ContentSourceWords';
import { agoOf, dateTimeOf, eventDatesOf, timingOf } from './DateWords';
import ListingCardFacts from './ListingCardFacts.vue';
import PillIcon from './PillIcon.vue';
import { PlaceKind } from './PlaceKind';
import { Glyph, kindGlyphOf } from './PostGlyphs';
import { postKindWords } from './PostLabels';
import { useScfdConsole } from './ScfdConsole';

/** A post as a table row that opens it. */
defineOptions({ name: 'ContentSourcePostRow' });
const props = defineProps<{ source: ContentSourceOverviewModel; post: ContentSourcePostModel }>();

const session = useScfdConsole();
const texts = computed(() => consoleTexts().posts);
/** An event's dates — `21 Nov`, `21–23 Nov` — with `ongoing` or `finished` once its stated end allows. */
const eventDates = computed(() => {
  const { startsAt, endsAt, eventTimingType } = props.post;
  const timing = eventTimingType ?? timingOf(startsAt, endsAt);
  const status =
    timing === EventTimingType.Ongoing || timing === EventTimingType.Finished || timing === EventTimingType.EndUnknown
      ? texts.value.eventStatuses[timing]
      : undefined;
  return [eventDatesOf(startsAt, endsAt), status].filter(Boolean).join(' · ') || undefined;
});
/** The page the post opens, `/sources/{id}/posts/{postId}`. */
const place = computed(
  () =>
    ({
      kind: PlaceKind.Source,
      id: props.source.contentSourceId,
      tab: ContentSourceTab.Posts,
      post: props.post.postId,
    }) as const,
);
const section = computed(() => (props.post.pipelineId ? session.sectionLabel(props.post.pipelineId) : '—'));
</script>

<template>
  <div
    role="row"
    class="relative grid min-h-16 grid-cols-[minmax(0,1fr)_minmax(7rem,max-content)_9rem_8rem] items-center gap-4 border-b border-border px-5 py-2 last:border-b-0 hover:bg-muted/40 has-[a[data-post-link]:focus-visible]:outline-2 has-[a[data-post-link]:focus-visible]:-outline-offset-2 has-[a[data-post-link]:focus-visible]:outline-ring @max-[46rem]/filters:grid-cols-[minmax(0,1fr)_minmax(6rem,max-content)]"
  >
    <span role="cell" class="min-w-0">
      <ConsoleLink
        :to="place"
        class="block max-w-full truncate text-start text-sm font-semibold outline-none after:absolute after:inset-0 after:content-['']"
        v-bind="{ 'data-post-link': '' }"
      >
        {{ props.post.title ?? texts.untitled }}
      </ConsoleLink>
      <ListingCardFacts v-if="props.post.listing" :listing="props.post.listing" :variant="InertPillVariant.Outline" />
      <template v-else>
        <span v-if="eventDates" class="block text-xs text-muted-foreground">{{ eventDates }}</span>
        <MetaInlineItem
          v-if="props.post.venue || props.post.city"
          :tone="MetaInlineItemTone.Muted"
          class="text-xs"
          v-bind="{ title: contentSourcePostPlace(props.post.venue, props.post.city) }"
        >
          <template #leading><Icon :icon="MapPin" :size="12" /></template>
          {{ contentSourcePostPlace(props.post.venue, props.post.city) }}
        </MetaInlineItem>
      </template>
      <InertPill v-if="props.post.duplicate" :variant="InertPillVariant.Outline" class="mt-1">
        {{ texts.pills.duplicate }}
      </InertPill>
      <InertPill v-if="props.post.status === PostStatus.Gone" :variant="InertPillVariant.Outline" class="mt-1">
        <template #leading><PillIcon :name="Glyph.Deleted" /></template>
        {{ texts.pills.removed }}
        <time v-if="props.post.goneAt" :datetime="props.post.goneAt" :title="dateTimeOf(props.post.goneAt)">
          {{ agoOf(props.post.goneAt) }}
        </time>
      </InertPill>
    </span>
    <span role="cell">
      <InertPill :variant="InertPillVariant.Outline">
        <template #leading><PillIcon :name="kindGlyphOf(props.post.type)" /></template>
        {{ postKindWords(props.post.type) }}
      </InertPill>
    </span>
    <span role="cell" class="truncate @max-[46rem]/filters:hidden">{{ section }}</span>
    <span
      role="cell"
      class="grid min-w-0 justify-items-start @max-[46rem]/filters:hidden"
      v-bind="{ 'data-touch-change': 'dense' }"
    >
      <Tooltip v-if="props.post.postedAt" :content="dateTimeOf(props.post.postedAt)" :open-delay="200">
        <span
          class="relative z-10 inline-flex min-h-6 items-center gap-1.5 text-sm tabular-nums"
          :class="FocusRing.Default"
          :aria-label="texts.dates.posted(agoOf(props.post.postedAt))"
          v-bind="{ tabindex: 0, 'data-post-date': 'posted' }"
        >
          <PillIcon :name="Glyph.Posted" class="text-muted-foreground" />
          <time :datetime="props.post.postedAt">{{ agoOf(props.post.postedAt) }}</time>
        </span>
      </Tooltip>
      <span v-else>—</span>
      <Tooltip :content="dateTimeOf(props.post.firstSeenAt)" :open-delay="200">
        <span
          class="relative z-10 inline-flex min-h-6 items-center gap-1.5 text-xs text-muted-foreground tabular-nums"
          :class="FocusRing.Default"
          :aria-label="texts.dates.collected(agoOf(props.post.firstSeenAt))"
          v-bind="{ tabindex: 0, 'data-post-date': 'collected' }"
        >
          <PillIcon :name="Glyph.Collected" />
          <time :datetime="props.post.firstSeenAt">{{ agoOf(props.post.firstSeenAt) }}</time>
        </span>
      </Tooltip>
    </span>
  </div>
</template>
