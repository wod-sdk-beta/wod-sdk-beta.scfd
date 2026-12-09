<script setup lang="ts">
import { computed, ref } from 'vue';
import { StringExtensions } from '@wow-two-beta/fe/foundation/formatters';
import { InertPill, InertPillVariant } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import {
  type ListingCardSummary,
  type PostSourceOverviewModel,
  type PostSourceProcessedPostModel,
  PostStatus,
  ProcessedSubjectType,
  ExtractionStatus,
} from '../../contracts';
import type { ConsolePlace } from './ScfdConsole';
import ConsoleLink from './ConsoleLink.vue';
import ListingCardFacts from './ListingCardFacts.vue';
import ListingOfferPill from './ListingOfferPill.vue';
import { listingOfferOf } from './ListingWords';
import OpenOriginalButton from './OpenOriginalButton.vue';
import PhotoGallery from './PhotoGallery.vue';
import PillIcon from './PillIcon.vue';
import PostCardDates from './PostCardDates.vue';
import { postCardAspectClass } from './PostGalleryStyles';
import PostLanguagePill from './PostLanguagePill.vue';
import ProviderMark from './ProviderMark.vue';
import PostSourceIcon from './PostSourceIcon.vue';
import PostSourceImage from './PostSourceImage.vue';
import { kindGlyphOf, Glyph, ReportedKind } from './PostGlyphs';
import { cardAnswer, subjectTypeWords, provenanceLines } from './ProcessedWords';
import { imageSrcOf, webUrlOf } from './PostSourceWords';
import { Size } from '@wow-two-beta/fe/foundation/styles';
import { UndeterminedLanguage } from './PostSourceSections';
import { ExtendedPlacement } from './ExtendedPlacement';

/**
 * The Processed gallery uses the Posts card ratio for the image or source tile and links across the card.
 * The detail page keeps the photo gallery in a bounded frame under the badges; its title and dates sit above the page.
 */
defineOptions({ name: 'ProcessedPostHeader' });
const props = withDefaults(
  defineProps<{
    source: Pick<PostSourceOverviewModel, 'postSourceId' | 'family' | 'faviconUrl'>;
    post: PostSourceProcessedPostModel;
    /** The source's images in capture order, including private copies when available. */
    imageUrls?: readonly string[];
    /** Where the title links, stretched over the card; omitted, the header is the page's photo frame and has no title. */
    to?: ConsolePlace;
    /** The facts to show on a listing's card. */
    listing?: ListingCardSummary;
  }>(),
  { imageUrls: undefined, to: undefined, listing: undefined },
);
defineSlots<{ listingStatus?(): unknown }>();

const tags = computed(() => props.post.tags);
const extraction = computed(() => props.post.extraction);
const answer = computed(() => cardAnswer(tags.value, extraction.value));
const failedImage = ref(false);
const image = computed(() => (failedImage.value ? undefined : imageSrcOf(props.post.imageUrl)));
const photos = computed(() => {
  const urls = props.imageUrls?.map(imageSrcOf).filter((url): url is string => !!url);
  const first = imageSrcOf(props.post.imageUrl);
  return urls?.length ? urls : first ? [first] : [];
});
const lines = computed(() => provenanceLines(tags.value, extraction.value));
const processedTitle = computed(
  () =>
    tags.value.about?.trim() ||
    tags.value.titleEn?.trim() ||
    extraction.value?.event?.name?.trim() ||
    (tags.value.answer.rule ? props.post.title : undefined) ||
    'Untitled processed post',
);
const postLanguage = computed(() => (props.post.language !== UndeterminedLanguage ? props.post.language : undefined));
const subjectHelp = computed(() => {
  if (tags.value.status !== ExtractionStatus.Done)
    return [`Tagging ${tags.value.status}`, tags.value.errorType].filter(Boolean).join(' · ');
  return tags.value.subjectType === ProcessedSubjectType.None
    ? 'The tagging pass found no event or listing in this post.'
    : undefined;
});
const subjectLabel = computed(() =>
  props.to && tags.value.status !== ExtractionStatus.Done
    ? `Tagging ${tags.value.status}`
    : subjectTypeWords(tags.value.subjectType),
);
const removed = computed(() => props.post.status === PostStatus.Gone);
const original = computed(() => (removed.value ? undefined : webUrlOf(props.post.url)));
/**
 * The card's badge row sits over the photo or the source tile in `tint`; the detail header's in `outline`. The card
 * always draws its dark panel, so the panel's pills stay `frost` with or without a photo.
 */
const variant = computed<InertPillVariant>(() => (props.to ? InertPillVariant.Tint : InertPillVariant.Outline));
const panelVariant = computed<InertPillVariant>(() => (props.to ? InertPillVariant.Frost : InertPillVariant.Outline));
const offer = computed(() => listingOfferOf(props.listing?.transactionType));
</script>

<template>
  <header
    class="relative isolate flex min-w-0 flex-col gap-3 p-4"
    :class="[
      props.to ? [postCardAspectClass, 'shrink-0 justify-between text-white'] : 'min-h-32',
      (props.to ? image : photos.length)
        ? props.to
          ? 'bg-muted'
          : 'bg-card'
        : 'bg-gradient-to-br from-primary-soft to-muted',
    ]"
  >
    <ul
      class="z-10 flex min-w-0 flex-wrap items-center gap-1.5 pe-10"
      :aria-label="props.to ? 'Processed post badges' : 'Subject type and processing method'"
    >
      <li v-if="offer" class="flex">
        <ListingOfferPill :transaction="props.listing?.transactionType" :variant="variant" />
      </li>
      <li v-else class="flex min-w-0">
        <Tooltip :content="subjectHelp" :is-disabled="!subjectHelp" :open-delay="150">
          <InertPill
            :variant="variant"
            :size="Size.Md"
            is-shrinkable
            v-bind="{ tabindex: subjectHelp ? 0 : undefined }"
          >
            <template #leading><PillIcon :name="kindGlyphOf(tags.subjectType ?? ReportedKind.Other)" /></template>
            {{ StringExtensions.toLowerCase(subjectLabel) }}
          </InertPill>
        </Tooltip>
      </li>
      <li v-if="props.to && postLanguage && !props.listing" class="flex shrink-0">
        <PostLanguagePill :language="postLanguage" :variant="variant" compact />
      </li>
      <li class="flex shrink-0">
        <ProviderMark
          :provider="answer.provider"
          :model="answer.model"
          :rule="answer.rule"
          :lines="lines"
          :variant="variant"
          :placement="ExtendedPlacement.BottomStart"
        />
      </li>
      <slot name="listingStatus"></slot>
    </ul>
    <PostSourceImage
      v-if="props.to && image"
      :src="image"
      preset="s3"
      alt=""
      class="absolute inset-0 -z-20 size-full object-cover object-center"
      :class="{ grayscale: removed }"
      loading="lazy"
      decoding="async"
      referrerpolicy="no-referrer"
      v-bind="{ 'data-post-image': '' }"
      @error="failedImage = true"
    />
    <PhotoGallery v-else-if="!props.to && photos.length" :images="photos" :is-muted="removed" fixed-height />
    <div v-else class="absolute end-4 top-1/2 -z-10 -translate-y-1/2 opacity-35" aria-hidden="true">
      <PostSourceIcon
        :family="props.source.family"
        :favicon-url="props.source.faviconUrl"
        :size="Size.Lg"
        bare
        decorative
      />
    </div>
    <div v-if="props.to" class="relative isolate grid min-w-0 gap-2">
      <div
        class="pointer-events-none absolute -inset-x-4 -top-8 -bottom-4 -z-10 bg-gradient-to-t from-black/80 via-black/45 to-transparent backdrop-blur-xl [-webkit-mask-image:linear-gradient(to_top,black_calc(100%_-_2rem),transparent)] [mask-image:linear-gradient(to_top,black_calc(100%_-_2rem),transparent)]"
        aria-hidden="true"
      ></div>
      <ConsoleLink
        :to="props.to"
        class="outline-none after:absolute after:-inset-[100rem] after:content-['']"
        :class="props.listing ? 'block h-0' : 'line-clamp-2 text-start text-sm font-semibold'"
        v-bind="{
          'data-processed-link': '',
          'aria-label': props.listing ? props.post.title || 'Open listing' : undefined,
        }"
      >
        <template v-if="!props.listing">{{ processedTitle }}</template>
      </ConsoleLink>
      <ListingCardFacts v-if="props.listing" :listing="props.listing" :variant="panelVariant" on-image processed />
      <div
        class="flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground"
        v-bind="{ 'data-post-metadata': '' }"
      >
        <PostCardDates
          :posted-at="props.post.postedAt"
          :collected-at="props.post.firstSeenAt"
          :listing="props.listing"
          :variant="panelVariant"
        />
        <InertPill
          v-if="removed"
          :variant="panelVariant"
          :size="Size.Md"
          class="shrink-0"
          v-bind="{ 'data-post-removed': '' }"
        >
          <template #leading><PillIcon :name="Glyph.Deleted" /></template>
          removed
        </InertPill>
      </div>
    </div>
    <OpenOriginalButton
      v-if="original"
      :href="original"
      :label="props.to ? 'Open the original post' : `Open the original of ${props.post.title ?? 'this post'}`"
      :suspect="props.post.status === PostStatus.Suspect"
      class="absolute top-3 right-3 z-20"
    />
  </header>
</template>
