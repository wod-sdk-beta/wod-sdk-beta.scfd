<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue';
import { House, ImageOff, MapPin } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';
import {
  CardLink,
  Carousel,
  CarouselSlide,
  CarouselSlides,
  CarouselViewport,
  DotsIndicator,
  InertPill,
  InertPillVariant,
  MediaCard,
} from '@wod-sdk-beta/fe/presentation/display';
import { type ContentSourceOverviewModel, type ContentSourcePostModel, PostStatus, SubjectType } from '../../contracts';
import {
  MediaCardCarouselControls,
  MediaCardReveal,
  OverMediaStyle,
  UnpicturedCardFade,
} from '../../to-extract/presentation/display/overMedia';
import { PostsTexts } from './texts/posts/PostsTexts';
import { SubjectsTexts } from './texts/subjects/SubjectsTexts';
import ConsoleLink from './ConsoleLink.vue';
import ContentSourceIcon from './ContentSourceIcon.vue';
import ContentSourceImage from './ContentSourceImage.vue';
import { ContentSourceTab } from './ContentSourceTab';
import { contentSourcePostPlace } from './ContentSourceWords';
import ListingCardFacts from './ListingCardFacts.vue';
import OpenOriginalButton from './OpenOriginalButton.vue';
import { PlaceKind } from './PlaceKind';
import PostCardDates from './PostCardDates.vue';
import { imagelessCardPillClass } from './PostGalleryStyles';
import type { PostLabel } from './PostLabels';
import PostPills from './PostPills.vue';
import { imageSrcOf, webUrlOf } from './WebAddresses';

/** A post as a card that opens it; it draws the shown photo, and the ones beside it once the reader reaches. */
defineOptions({ name: 'ContentSourcePostCard' });
const props = defineProps<{
  source: ContentSourceOverviewModel;
  post: ContentSourcePostModel;
  /** The labels the list's filters already state, which the card drops. */
  statedLabels: ReadonlySet<PostLabel>;
  /** The photos that failed, which the list keeps across the cards it remounts. */
  failedImages: ReadonlySet<string>;
  /** The photo the carousel shows. */
  imageIndex: number;
}>();
const emit = defineEmits<{ 'update:imageIndex': [index: number]; imageFailed: [src: string] }>();

const FallbackTileClass = 'absolute inset-0 grid place-items-center bg-gradient-to-br from-primary-soft to-muted';
/** The card's text box ends at the card's foot, so a date pill's reach below it is not clipped; nothing moves. */
const DateReachClass = '[&_[data-media-card-text]]:-mb-4 [&_[data-media-card-text]]:pb-4';

const texts = PostsTexts;
/** Whether the reader has hovered, touched, focused or turned the card. */
const isReached = ref(false);
/** The slides whose photo is drawn; one stays drawn, so turning back never fetches it again. */
const drawnSlides = reactive(new Set<number>());
const loadedImages = reactive(new Set<string>());

/** The post's usable photos, in order. */
const images = computed(() => props.post.imageUrls.map((url) => imageSrcOf(url)).filter((src): src is string => !!src));
/** Whether a photo lies behind the pills: the one the carousel shows has loaded. */
const isPictured = computed(() => {
  const src = images.value[props.imageIndex];
  return src !== undefined && loadedImages.has(src);
});
const isListing = computed(() => props.post.type === SubjectType.Listing || !!props.post.listing);
/** Whether label pills lie at the top start, over the photo; the photo dots then sit below them. */
const hasTopPills = computed(
  () =>
    !!props.post.listing ||
    props.post.status === PostStatus.Gone ||
    !!props.post.publisherCategory?.trim() ||
    !!props.post.language,
);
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
/** Why the post has no working link out: it is gone from its source, or it never had a link. */
const unavailableWords = computed(() =>
  props.post.status === PostStatus.Gone ? texts.unavailable.removed : texts.unavailable.noLink,
);

/** Draws the shown slide's photo and, once the card is reached, the two beside it, round the loop's ends too. */
watch(
  [() => props.imageIndex, () => images.value.length, isReached],
  ([shown, count, reached]) => {
    for (const step of reached ? [-1, 0, 1] : [0]) drawnSlides.add((shown + step + count) % count);
  },
  { immediate: true },
);

/** Shows another photo; a turn reaches the card even where no pointer or focus came first. */
function turnTo(index: number) {
  isReached.value = true;
  emit('update:imageIndex', index);
}
</script>

<template>
  <MediaCard
    :class="[imagelessCardPillClass, UnpicturedCardFade, DateReachClass]"
    v-bind="{ 'data-post-card': '', 'data-pictured': isPictured ? '' : undefined }"
    :is-dimmed="props.post.status === PostStatus.Gone"
    panel-height="100%"
    @pointerenter="isReached = true"
    @focusin="isReached = true"
  >
    <CardLink as-child>
      <ConsoleLink
        :to="place"
        :class="isListing ? 'block h-0' : 'line-clamp-2 text-start text-sm font-semibold'"
        v-bind="{
          'data-post-link': '',
          'aria-label': isListing ? props.post.title || texts.list.openListing : undefined,
        }"
      >
        <template v-if="!isListing">{{ props.post.title ?? texts.untitled }}</template>
      </ConsoleLink>
    </CardLink>
    <InertPill v-if="props.post.duplicate" :variant="InertPillVariant.Frost" class="w-fit">
      {{ texts.pills.duplicate }}
    </InertPill>
    <ListingCardFacts
      v-if="props.post.listing"
      :listing="props.post.listing"
      :variant="InertPillVariant.Frost"
      on-image
    />
    <p v-else-if="props.post.venue || props.post.city" class="flex items-center gap-1.5 text-xs text-white/80">
      <Icon :icon="MapPin" :size="12" />
      {{ contentSourcePostPlace(props.post.venue, props.post.city) }}
    </p>
    <!-- The pills' 44px reach sits 6px low: half their gap above, the card's foot below. -->
    <PostCardDates
      class="pointer-coarse:[&_[data-post-age]]:after:mt-1.5"
      :posted-at="props.post.postedAt"
      :collected-at="props.post.firstSeenAt"
      :last-updated-at="props.post.lastUpdatedAt"
      :removed-at="props.post.goneAt"
      :variant="InertPillVariant.Frost"
    />
    <template v-if="hasTopPills" #topStart>
      <InertPill v-if="props.post.listing" :variant="InertPillVariant.Tint" v-bind="{ 'data-listing-category': '' }">
        <template #leading><Icon :icon="House" :size="12" /></template>
        {{ SubjectsTexts.listing.category }}
      </InertPill>
      <PostPills
        v-if="!props.post.listing || props.post.status === PostStatus.Gone"
        :publisher-category="props.post.publisherCategory"
        :publisher-category-key="props.post.publisherCategoryKey"
        :language="props.post.language"
        :removed="props.post.status === PostStatus.Gone"
        :hidden="props.statedLabels"
        class="max-w-44"
        :tone="InertPillVariant.Tint"
        on-image
        compact
        v-bind="{ 'data-card-top-pills': '' }"
      />
    </template>
    <template v-if="images.length" #media>
      <Carousel
        :index="props.imageIndex"
        :can-loop="images.length > 1"
        class="absolute inset-0 size-full"
        @update:index="turnTo"
      >
        <CarouselViewport class="size-full rounded-none" v-bind="{ tabindex: -1, 'aria-label': texts.list.photosOf }">
          <CarouselSlides class="size-full">
            <CarouselSlide v-for="(src, slide) in images" :key="src" class="relative">
              <div v-if="props.failedImages.has(src)" :class="FallbackTileClass">
                <Icon
                  :icon="ImageOff"
                  :size="28"
                  class="text-muted-foreground"
                  v-bind="{ 'aria-label': texts.list.imageUnavailable }"
                />
              </div>
              <!-- A lazy photo beside the shown one is clipped away, so some engines would not fetch it. -->
              <ContentSourceImage
                v-else-if="drawnSlides.has(slide)"
                :src="src"
                preset="s3"
                alt=""
                class="size-full object-cover"
                :loading="slide === props.imageIndex ? 'lazy' : 'eager'"
                decoding="async"
                referrerpolicy="no-referrer"
                v-bind="{ 'data-post-image': '' }"
                @load="loadedImages.add(src)"
                @error="emit('imageFailed', src)"
                @vue:unmounted="loadedImages.delete(src)"
              />
            </CarouselSlide>
          </CarouselSlides>
        </CarouselViewport>
        <MediaCardCarouselControls v-if="images.length > 1" v-bind="{ 'data-touch-change': 'reveal' }" />
      </Carousel>
    </template>
    <template v-else #fallback>
      <ContentSourceIcon
        :platform-instance-type="props.source.platformInstanceType"
        :read-method="props.source.readMethod"
        :favicon-url="props.source.faviconUrl"
        :size="Size.Lg"
        bare
      />
    </template>
    <template v-if="images.length > 1" #topCenter>
      <DotsIndicator
        :count="images.length"
        :index="props.imageIndex"
        :visible-count="5"
        class="pointer-events-none rounded-full px-2 py-1.5"
        :class="[OverMediaStyle.Mark, MediaCardReveal, { 'mt-8': hasTopPills }]"
        v-bind="{ 'data-touch-change': 'reveal' }"
      />
    </template>
    <template #topEnd>
      <OpenOriginalButton
        :href="props.post.status === PostStatus.Gone ? undefined : webUrlOf(props.post.url)"
        :label="props.post.title ? texts.original.openOf(props.post.title) : texts.original.openOfThis"
        :suspect="props.post.status === PostStatus.Suspect"
        :unavailable="unavailableWords"
        class="relative"
      />
    </template>
  </MediaCard>
</template>
