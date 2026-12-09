<script setup lang="ts">
import { computed, reactive, ref, useTemplateRef } from 'vue';
import { House, ImageOff, MapPin, RefreshCw } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { resolveElement } from '@wow-two-beta/fe/foundation/dom';
import { LoadMoreStateExtensions } from '@wow-two-beta/fe/foundation/virtualization';
import {
  CardLink,
  Carousel,
  CarouselNext,
  CarouselPrev,
  CarouselSlide,
  CarouselSlides,
  CarouselViewport,
  DotsIndicator,
  MediaCard,
  MetaInlineItem,
  InertPillVariant,
  MetaInlineItemTone,
  InertPill,
} from '@wow-two-beta/fe/presentation/display';
import {
  Button,
  LoadMoreButton,
  NewItemsButton,
  ButtonShape,
  ButtonVariant,
} from '@wow-two-beta/fe/presentation/actions';
import { DataRegion } from '@wow-two-beta/fe/presentation/feedback';
import { Grid } from '@wow-two-beta/fe/presentation/layout';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import {
  type PostSourceOverviewModel,
  type PostSourcePostModel,
  PostStatus,
  SubjectType,
  EventTimingType,
  PostSourcePostFilterKey,
} from '../../contracts';

import ConsoleLink from './ConsoleLink.vue';
import ListingCardFacts from './ListingCardFacts.vue';
import { ListingCategoryWord } from './ListingWords';

import OpenOriginalButton from './OpenOriginalButton.vue';
import PillIcon from './PillIcon.vue';
import PostCardDates from './PostCardDates.vue';
import { postGalleryMinColumnWidth } from './PostGalleryStyles';

import PostPills from './PostPills.vue';
import { kindGlyphOf, Glyph } from './PostGlyphs';

import { labelsStatedBy } from './PostLabels';

import PostSourceFilterBar from './PostSourceFilterBar.vue';
import PostSourceIcon from './PostSourceIcon.vue';
import PostSourceImage from './PostSourceImage.vue';
import { useScfdConsole } from './ScfdConsole';

import {
  PostSourceFilterBarAttribute,
  postSourceFilterBarClass,
  postSourceNewItemsClass,
} from './PostSourceHeadStyles';

import { usePostSourcePostPages } from './UsePostSourcePostPages';

import {
  agoOf,
  dateTimeOf,
  eventDatesOf,
  imageSrcOf,
  postSourcePostPlace,
  timingOf,
  webUrlOf,
  GalleryView,
} from './PostSourceWords';
import { CoarseHitArea, Size, Tone, FocusRing } from '@wow-two-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

import { PostSourceTab } from './PostSourceTab';

/**
 * A source's posts under the shared `PostSourceFilterBar` (search, type pills, the Posted · Collected · Deleted sort, and
 * the summary counting the matches against the source's posts, `12 of 88`, whose filters button opens the section,
 * language and availability panel), as rows or cards. A card drops a pill a single-value filter, or the source's one
 * language, already states. A row's dates cell reads the publication and first collection ages, each with its exact
 * time on hover; the section and dates columns drop when the tab is narrower than 46rem. A card is filled edge to edge by the post's first image, its text at the bottom where the blur
 * fades into the image. The publication and first collection ages share a line when they fit. Missing images show the source icon
 * and failed images show an unavailable-image icon. The grid shares its card width with the Processed tab. The pool
 * keeps posts of every kind; a subscriber receives only its matches. A post opens on its own page, with its facts and
 * revisions — revisions never show in the list. This is the raw view: only what the source gave and its reader mapped,
 * no AI tag or extraction; those show on the Processed tab. Pages load through `useLoadMore`: `Show more` once,
 * then by scroll, which stays automatic across a filter, sort or search change. A new or finished collection, tab focus
 * and a return to the tab refresh the head; new posts wait behind the `N new` pill while the reader is away from the top.
 *
 * Touch: a finger has no hover, so under `(hover: none)` a card's image arrows and its photo dots show at rest
 * (`data-touch-change="reveal"`, opacity only); the arrows keep their 32px look and reach 44px through
 * `CoarseHitArea`. Everything else looks as it does under a mouse at the same width.
 */
defineOptions({ name: 'PostSourcePostsTab' });
const props = withDefaults(defineProps<{ source: PostSourceOverviewModel; view?: GalleryView }>(), {
  view: GalleryView.Rows,
});
const session = useScfdConsole();
const rowsList = useTemplateRef<HTMLElement>('post-list');
const cardsList = useTemplateRef<InstanceType<typeof Grid>>('post-cards');
const list = computed(() => rowsList.value ?? resolveElement(cardsList.value));
const { search, filters, sort, displayedFilters, page, loader } = usePostSourcePostPages(
  () => props.source,
  list,
  () => (props.view === GalleryView.Cards ? 'grid' : 'list'),
);
// `@wow-two-beta/fe/query`'s `useRefresh` needs TanStack, which this package does not take; the button waits here.
const refreshing = ref(false);
async function refresh() {
  refreshing.value = true;
  try {
    await loader.refresh();
  } finally {
    refreshing.value = false;
  }
}
/** The one language every matching post shares, so the cards can drop their language pill. */
const uniformLanguage = computed(() => {
  const options = page.value?.facets
    .find((facet) => facet.key === PostSourcePostFilterKey.Language)
    ?.options.filter((option) => option.count > 0);
  return options?.length === 1 && options[0]!.count === page.value?.matched ? options[0]!.value : undefined;
});
/** The source's post count from its overview, until the first page brings the query's own `total`. */
const postSourceTotal = computed(
  () => props.source.postCount ?? props.source.sections.reduce((sum, section) => sum + section.posts, 0),
);
const narrowed = computed(() => search.value.trim() !== '' || Object.keys(filters.value).length > 0);
/** The count is pending until the first page of a search or filter lands, and after a failed read. */
const counting = computed(() => !page.value || !LoadMoreStateExtensions.isSettled(loader.state.value));
/** The labels a single-value filter (or a source's one language) already states, which the cards drop. */
const statedLabels = computed(() => {
  const shown = displayedFilters.value;
  return labelsStatedBy({
    section: shown.section ?? [],
    language: uniformLanguage.value ? [uniformLanguage.value] : (shown.language ?? []),
    state: shown.availability?.length === 1 && shown.availability[0] === PostStatus.Gone ? ['removed'] : [],
  });
});

/** The status line after each landed page and at the end: how many of the matching posts are loaded. */
function loadedWords(loaded: number) {
  return `${loaded} of ${loader.total.value ?? loaded} posts loaded`;
}

/** An event's dates — `21 Nov`, `21–23 Nov` — with `ongoing` or `finished` once its stated end allows. */
function startOf(post: PostSourcePostModel) {
  return [eventDatesOf(post.startsAt, post.endsAt), eventStatusOf(post)].filter(Boolean).join(' · ') || undefined;
}
function eventStatusOf(post: PostSourcePostModel) {
  if (!post.eventTimingType) return timingOf(post.startsAt, post.endsAt);
  if (post.eventTimingType === EventTimingType.EndUnknown) return 'end unknown';
  return post.eventTimingType === EventTimingType.Ongoing || post.eventTimingType === EventTimingType.Finished
    ? post.eventTimingType
    : undefined;
}
/** Why a post has no working link out: it is gone from its source, or it never had a link. */
function unavailableWords(post: PostSourcePostModel) {
  return post.status === PostStatus.Gone ? 'Removed from the source' : 'No link to the original';
}
/** Whether a card draws label pills at its top start, over the photo; the photo dots then sit below them. */
function hasTopPills(post: PostSourcePostModel) {
  return !!post.listing || post.status === PostStatus.Gone || !!post.publisherCategory?.trim() || !!post.language;
}
function isListingCard(post: PostSourcePostModel) {
  return post.type === SubjectType.Listing || !!post.listing;
}
/** Which image each card's carousel shows, by post. */
const imageIndexes = ref<Record<string, number>>({});
function imageIndexOf(post: PostSourcePostModel) {
  return imageIndexes.value[post.postId] ?? 0;
}
function showImage(post: PostSourcePostModel, index: number) {
  imageIndexes.value = { ...imageIndexes.value, [post.postId]: index };
}
/** The page a post opens, `/sources/{id}/posts/{postId}`. */
/** Image navigation appears when a card has multiple photos and receives pointer or keyboard attention. */
const ArrowClass = `z-20 size-8 border border-white/20 bg-black/35 text-white ring-0 backdrop-blur-md opacity-0 transition-opacity hover:bg-black/55 group-hover/post-card:opacity-100 group-focus-within/post-card:opacity-100 [@media(hover:none)]:opacity-100 ${CoarseHitArea.After}`;
const FallbackTileClass = 'absolute inset-0 grid place-items-center bg-gradient-to-br from-primary-soft to-muted';
// Retain a failed image's fallback when virtualization remounts the card.
const failedImages = reactive(new Set<string>());
/** A post's usable images in order: the list's `imageUrls`, else its first image alone. */
function imagesOf(post: PostSourcePostModel) {
  const urls = post.imageUrls?.length ? post.imageUrls : post.imageUrl ? [post.imageUrl] : [];
  return urls.map((url) => imageSrcOf(url)).filter((src): src is string => !!src);
}
function placeOf(post: PostSourcePostModel) {
  return {
    kind: PlaceKind.Source,
    id: props.source.postSourceId,
    tab: PostSourceTab.Posts,
    post: post.postId,
  } as const;
}
function sectionOf(post: PostSourcePostModel) {
  return post.pipelineId ? session.sectionLabel(post.pipelineId) : '—';
}
</script>

<template>
  <div class="@container/filters flex min-w-0 flex-col gap-4">
    <div :class="postSourceFilterBarClass" v-bind="{ [PostSourceFilterBarAttribute]: '' }">
      <PostSourceFilterBar
        v-model:search="search"
        v-model:filters="filters"
        v-model:sort="sort"
        :facets="page?.facets"
        :matched="page?.matched ?? 0"
        :total="page?.total ?? postSourceTotal"
        :is-counting="counting"
      >
        <template #summary-actions>
          <Tooltip content="Refresh posts">
            <Button
              :variant="ButtonVariant.Ghost"
              :tone="Tone.Neutral"
              :size="Size.Sm"
              :shape="ButtonShape.Circle"
              aria-label="Refresh posts"
              :is-disabled="refreshing"
              :aria-busy="refreshing || undefined"
              @click="refresh"
            >
              <Icon :icon="RefreshCw" :size="16" :class="refreshing && 'animate-spin motion-reduce:animate-none'" />
            </Button>
          </Tooltip>
        </template>
      </PostSourceFilterBar>
    </div>
    <DataRegion
      v-bind="loader.region.value"
      :empty-title="narrowed ? 'No post matches' : 'No posts yet'"
      :empty-description="narrowed ? undefined : 'They appear after the first collection.'"
      unavailable-title="Could not load this source's posts"
      @retry="refresh"
    >
      <NewItemsButton
        :loader="loader"
        :label="(count: number) => `${count} new ${count === 1 ? 'post' : 'posts'}`"
        :class="postSourceNewItemsClass"
      />
      <div
        v-if="props.view === GalleryView.Rows"
        class="overflow-hidden rounded-2xl border border-border bg-card"
        role="table"
        aria-label="Posts"
        :aria-rowcount="(loader.total.value ?? 0) + 1"
      >
        <div
          role="row"
          class="grid grid-cols-[minmax(0,1fr)_7rem_9rem_8rem] gap-4 border-b border-border px-5 py-2.5 text-xs font-semibold text-muted-foreground @max-[46rem]/filters:grid-cols-[minmax(0,1fr)_6rem]"
        >
          <span role="columnheader">Post</span>
          <span role="columnheader">Kind</span>
          <span role="columnheader" class="@max-[46rem]/filters:hidden">Collection section</span>
          <span role="columnheader" class="@max-[46rem]/filters:hidden">Dates</span>
        </div>
        <div ref="post-list" role="rowgroup" v-bind="loader.listAttrs.value">
          <template v-for="{ item: post, index, key } in loader.rows.value" :key="key">
            <div
              v-if="!post"
              aria-hidden="true"
              class="grid min-h-16 grid-cols-[minmax(0,1fr)_7rem_9rem_8rem] items-center gap-4 border-b border-border px-5 py-2.5 last:border-b-0 @max-[46rem]/filters:grid-cols-[minmax(0,1fr)_6rem]"
              v-bind="loader.itemAttrs(index)"
            >
              <span class="h-4 w-3/4 animate-pulse rounded bg-muted motion-reduce:animate-none"></span>
              <span class="h-5 w-16 animate-pulse rounded-full bg-muted motion-reduce:animate-none"></span>
              <span
                class="h-4 w-20 animate-pulse rounded bg-muted motion-reduce:animate-none @max-[46rem]/filters:hidden"
              ></span>
              <span
                class="h-4 w-14 animate-pulse rounded bg-muted motion-reduce:animate-none @max-[46rem]/filters:hidden"
              ></span>
            </div>
            <div
              v-else
              role="row"
              :aria-rowindex="index + 2"
              v-bind="loader.itemAttrs(index)"
              class="relative grid min-h-16 grid-cols-[minmax(0,1fr)_7rem_9rem_8rem] items-center gap-4 border-b border-border px-5 py-2.5 last:border-b-0 hover:bg-muted/40 has-[a[data-post-link]:focus-visible]:outline-2 has-[a[data-post-link]:focus-visible]:-outline-offset-2 has-[a[data-post-link]:focus-visible]:outline-ring @max-[46rem]/filters:grid-cols-[minmax(0,1fr)_6rem]"
            >
              <span role="cell" class="min-w-0">
                <ConsoleLink
                  :to="placeOf(post)"
                  class="block max-w-full truncate text-start text-sm font-semibold outline-none after:absolute after:inset-0 after:content-['']"
                  v-bind="{ 'data-post-link': '' }"
                >
                  {{ post.title ?? 'Untitled post' }}
                </ConsoleLink>
                <ListingCardFacts v-if="post.listing" :listing="post.listing" :variant="InertPillVariant.Outline" />
                <template v-else>
                  <span v-if="startOf(post)" class="block text-xs text-muted-foreground">{{ startOf(post) }}</span>
                  <MetaInlineItem
                    v-if="post.venue || post.city"
                    :tone="MetaInlineItemTone.Muted"
                    class="text-xs"
                    v-bind="{ title: postSourcePostPlace(post.venue, post.city) }"
                  >
                    <template #leading><Icon :icon="MapPin" :size="12" /></template>
                    {{ postSourcePostPlace(post.venue, post.city) }}
                  </MetaInlineItem>
                </template>
                <InertPill v-if="post.duplicate" :variant="InertPillVariant.Outline" class="mt-1">duplicate</InertPill>
                <InertPill v-if="post.status === PostStatus.Gone" :variant="InertPillVariant.Outline" class="mt-1">
                  <template #leading><PillIcon :name="Glyph.Deleted" /></template>
                  removed
                </InertPill>
              </span>
              <span role="cell">
                <InertPill :variant="InertPillVariant.Outline">
                  <template #leading><PillIcon :name="kindGlyphOf(post.type)" /></template>
                  {{ post.type.toLowerCase() }}
                </InertPill>
              </span>
              <span role="cell" class="truncate @max-[46rem]/filters:hidden">{{ sectionOf(post) }}</span>
              <span role="cell" class="grid min-w-0 justify-items-start gap-0.5 @max-[46rem]/filters:hidden">
                <Tooltip v-if="post.postedAt" :content="dateTimeOf(post.postedAt)" :open-delay="200">
                  <span
                    class="relative z-10 inline-flex items-center gap-1.5 text-sm tabular-nums"
                    :class="FocusRing.Default"
                    :aria-label="`Posted ${agoOf(post.postedAt)}`"
                    v-bind="{ tabindex: 0, 'data-post-date': 'posted' }"
                  >
                    <PillIcon :name="Glyph.Posted" class="text-muted-foreground" />
                    <time :datetime="post.postedAt">{{ agoOf(post.postedAt) }}</time>
                  </span>
                </Tooltip>
                <span v-else>—</span>
                <Tooltip :content="dateTimeOf(post.firstSeenAt)" :open-delay="200">
                  <span
                    class="relative z-10 inline-flex items-center gap-1.5 text-xs text-muted-foreground tabular-nums"
                    :class="FocusRing.Default"
                    :aria-label="`Collected ${agoOf(post.firstSeenAt)}`"
                    v-bind="{ tabindex: 0, 'data-post-date': 'collected' }"
                  >
                    <PillIcon :name="Glyph.Collected" />
                    <time :datetime="post.firstSeenAt">{{ agoOf(post.firstSeenAt) }}</time>
                  </span>
                </Tooltip>
              </span>
            </div>
          </template>
        </div>
      </div>
      <Grid
        v-else
        ref="post-cards"
        as="ul"
        :min-column-width="postGalleryMinColumnWidth"
        :gap="{ base: '3', sm: '4' }"
        v-bind="{ 'aria-label': 'Posts', ...loader.listAttrs.value }"
      >
        <template v-for="{ item: post, index, key } in loader.rows.value" :key="key">
          <li v-if="!post" aria-hidden="true" class="min-w-0" v-bind="loader.itemAttrs(index)">
            <div class="aspect-[4/5] animate-pulse rounded-2xl bg-muted motion-reduce:animate-none"></div>
          </li>
          <li
            v-else
            :aria-posinset="index + 1"
            :aria-setsize="loader.total.value ?? -1"
            v-bind="loader.itemAttrs(index)"
            class="min-w-0"
          >
            <MediaCard class="group/post-card" :is-dimmed="post.status === PostStatus.Gone" panel-height="100%">
              <CardLink as-child>
                <ConsoleLink
                  :to="placeOf(post)"
                  :class="isListingCard(post) ? 'block h-0' : 'line-clamp-2 text-start text-sm font-semibold'"
                  v-bind="{
                    'data-post-link': '',
                    'aria-label': isListingCard(post) ? post.title || 'Open listing' : undefined,
                  }"
                >
                  <template v-if="!isListingCard(post)">{{ post.title ?? 'Untitled post' }}</template>
                </ConsoleLink>
              </CardLink>
              <InertPill v-if="post.duplicate" :variant="InertPillVariant.Frost" class="w-fit">duplicate</InertPill>
              <ListingCardFacts
                v-if="post.listing"
                :listing="post.listing"
                :variant="InertPillVariant.Frost"
                on-image
              />
              <p v-else-if="post.venue || post.city" class="flex items-center gap-1.5 text-xs text-white/80">
                <Icon :icon="MapPin" :size="12" />
                {{ postSourcePostPlace(post.venue, post.city) }}
              </p>
              <PostCardDates
                :posted-at="post.postedAt"
                :collected-at="post.firstSeenAt"
                :last-updated-at="post.lastUpdatedAt"
                :listing="post.listing"
                :variant="InertPillVariant.Frost"
              />
              <template v-if="hasTopPills(post)" #topStart>
                <InertPill
                  v-if="post.listing"
                  :variant="InertPillVariant.Tint"
                  v-bind="{ 'data-listing-category': '' }"
                >
                  <template #leading><Icon :icon="House" :size="12" /></template>
                  {{ ListingCategoryWord }}
                </InertPill>
                <PostPills
                  v-if="!post.listing || post.status === PostStatus.Gone"
                  :publisher-category="post.publisherCategory"
                  :language="post.language"
                  :removed="post.status === PostStatus.Gone"
                  :hidden="statedLabels"
                  class="max-w-44"
                  :tone="InertPillVariant.Tint"
                  on-image
                  compact
                  v-bind="{ 'data-card-top-pills': '' }"
                />
              </template>
              <template v-if="imagesOf(post).length" #media>
                <Carousel
                  :index="imageIndexOf(post)"
                  :can-loop="imagesOf(post).length > 1"
                  class="absolute inset-0 size-full"
                  @update:index="showImage(post, $event)"
                >
                  <CarouselViewport
                    class="size-full rounded-none"
                    v-bind="{ tabindex: -1, 'aria-label': 'Photos of this post' }"
                  >
                    <CarouselSlides class="size-full">
                      <CarouselSlide v-for="src in imagesOf(post)" :key="src" class="relative">
                        <PostSourceImage
                          v-if="!failedImages.has(src)"
                          :src="src"
                          preset="s3"
                          alt=""
                          class="size-full object-cover"
                          loading="lazy"
                          decoding="async"
                          referrerpolicy="no-referrer"
                          v-bind="{ 'data-post-image': '' }"
                          @error="failedImages.add(src)"
                        />
                        <div v-else :class="FallbackTileClass">
                          <Icon
                            :icon="ImageOff"
                            :size="28"
                            class="text-muted-foreground"
                            v-bind="{ 'aria-label': 'Image unavailable' }"
                          />
                        </div>
                      </CarouselSlide>
                    </CarouselSlides>
                  </CarouselViewport>
                  <template v-if="imagesOf(post).length > 1">
                    <CarouselPrev :class="ArrowClass" class="left-2" v-bind="{ 'data-touch-change': 'reveal' }" />
                    <CarouselNext :class="ArrowClass" class="right-2" v-bind="{ 'data-touch-change': 'reveal' }" />
                  </template>
                </Carousel>
              </template>
              <template v-else #fallback>
                <PostSourceIcon
                  :type="props.source.type"
                  :read-method="props.source.readMethod"
                  :favicon-url="props.source.faviconUrl"
                  :size="Size.Lg"
                  bare
                />
              </template>
              <template v-if="imagesOf(post).length > 1" #topCenter>
                <DotsIndicator
                  :count="imagesOf(post).length"
                  :index="imageIndexOf(post)"
                  :visible-count="5"
                  class="pointer-events-none rounded-full bg-black/30 px-2 py-1.5 text-white opacity-0 backdrop-blur-md transition-opacity group-hover/post-card:opacity-100 group-focus-within/post-card:opacity-100 [@media(hover:none)]:opacity-100"
                  :class="{ 'mt-8': hasTopPills(post) }"
                  v-bind="{ 'data-touch-change': 'reveal' }"
                />
              </template>
              <template #topEnd>
                <OpenOriginalButton
                  :href="post.status === PostStatus.Gone ? undefined : webUrlOf(post.url)"
                  :label="`Open the original of ${post.title ?? 'this post'}`"
                  :suspect="post.status === PostStatus.Suspect"
                  :unavailable="unavailableWords(post)"
                  class="relative"
                />
              </template>
            </MediaCard>
          </li>
        </template>
      </Grid>
      <LoadMoreButton
        :loader="loader"
        :announce-loaded="(_added: number, loaded: number) => loadedWords(loaded)"
        :announce-end="loadedWords"
      />
    </DataRegion>
  </div>
</template>
