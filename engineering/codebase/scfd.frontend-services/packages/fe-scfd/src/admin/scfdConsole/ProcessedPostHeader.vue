<script setup lang="ts">
import { computed, ref } from 'vue';
import { StringExtensions } from '@wod-sdk-beta/fe/foundation/formatters';
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type ListingCardSummary,
  type ContentSourceOverviewModel,
  type ContentSourceProcessedPostModel,
  PostStatus,
  PostSubjectType,
  ExtractionStatus,
} from '../../contracts';
import { OverMediaStyle, UnpicturedCardFade } from '../../to-extract/presentation/display/overMedia';
import type { ConsolePlace } from './ScfdConsole';
import { consoleTexts } from './ConsoleLanguage';
import ConsoleLink from './ConsoleLink.vue';
import ListingCardFacts from './ListingCardFacts.vue';
import ListingOfferPill from './ListingOfferPill.vue';
import { listingOfferOf } from './ListingWords';
import OpenOriginalButton from './OpenOriginalButton.vue';
import PhotoGallery from './PhotoGallery.vue';
import PillIcon from './PillIcon.vue';
import PostCardDates from './PostCardDates.vue';
import { postCardAspectClass, imagelessCardPillClass } from './PostGalleryStyles';
import PostLanguagePill from './PostLanguagePill.vue';
import ProviderMark from './ProviderMark.vue';
import ContentSourceIcon from './ContentSourceIcon.vue';
import ContentSourceImage from './ContentSourceImage.vue';
import { kindGlyphOf, Glyph, ReportedKind } from './PostGlyphs';
import { cardAnswer, provenanceLines } from './ModelAnswerWords';
import { failureReasonWords, passStatusWords } from './ProcessingPassWords';
import { subjectTypeWords } from './TagWords';
import { imageSrcOf, webUrlOf } from './WebAddresses';
import { CoarseHitArea, Size } from '@wod-sdk-beta/fe/foundation/styles';
import { UndeterminedLanguage } from './ContentSourceSections';
import { ExtendedPlacement } from '../../to-extract/foundation/primitives/anchoredPositioner/ExtendedPlacement';

/** The Processed card's image head, and the detail page's bounded photo frame under the badges. */
defineOptions({ name: 'ProcessedPostHeader' });
const props = withDefaults(
  defineProps<{
    source: Pick<ContentSourceOverviewModel, 'contentSourceId' | 'platformInstanceType' | 'faviconUrl'>;
    post: ContentSourceProcessedPostModel;
    /** The source's images in capture order, including private copies when available. */
    imageUrls?: readonly string[];
    /** Where the title links, stretched over the card; omitted, the header is the photo frame with no title. */
    to?: ConsolePlace;
    /** The facts to show on a listing's card. */
    listing?: ListingCardSummary;
  }>(),
  { imageUrls: undefined, to: undefined, listing: undefined },
);
defineSlots<{ listingStatus?(): unknown }>();

const texts = computed(() => consoleTexts().processing.card);
const tags = computed(() => props.post.tags);
const extraction = computed(() => props.post.extraction);
const answer = computed(() => cardAnswer(tags.value, extraction.value));
const failedImage = ref(false);
const image = computed(() => (failedImage.value ? undefined : imageSrcOf(props.post.imageUrl)));
/** The photo the card has drawn; until it loads, the card is as pale as one with none. */
const drawnImage = ref<string>();
const isPictured = computed(() => !!image.value && drawnImage.value === image.value);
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
    texts.value.untitled,
);
const postLanguage = computed(() => (props.post.language !== UndeterminedLanguage ? props.post.language : undefined));
const subjectHelp = computed(() => {
  const { status, errorType, subjectType } = tags.value;
  if (status !== ExtractionStatus.Done)
    return [texts.value.taggingState(passStatusWords(status)), errorType && failureReasonWords(errorType)]
      .filter(Boolean)
      .join(' · ');
  return subjectType === PostSubjectType.None ? texts.value.noSubject : undefined;
});
const subjectLabel = computed(() =>
  props.to && tags.value.status !== ExtractionStatus.Done
    ? texts.value.taggingState(passStatusWords(tags.value.status))
    : subjectTypeWords(tags.value.subjectType),
);
const removed = computed(() => props.post.status === PostStatus.Gone);
const original = computed(() => (removed.value ? undefined : webUrlOf(props.post.url)));
/** The card's badges sit over the photo in `tint`, the detail header's in `outline`; the card's panel stays `frost`. */
const variant = computed<InertPillVariant>(() => (props.to ? InertPillVariant.Tint : InertPillVariant.Outline));
const panelVariant = computed<InertPillVariant>(() => (props.to ? InertPillVariant.Frost : InertPillVariant.Outline));
const offer = computed(() => listingOfferOf(props.listing?.transactionType));
</script>

<template>
  <header
    class="relative isolate flex min-w-0 flex-col gap-3 p-4"
    :class="[
      props.to ? [postCardAspectClass, 'shrink-0 justify-between text-white'] : 'min-h-32 [--control-shade:0.6]',
      (props.to ? image : photos.length)
        ? props.to
          ? 'bg-muted'
          : 'bg-card'
        : 'bg-gradient-to-br from-primary-soft to-muted',
      props.to && [imagelessCardPillClass, UnpicturedCardFade],
    ]"
    v-bind="{ 'data-pictured': isPictured ? '' : undefined }"
  >
    <ul
      class="z-10 flex min-w-0 flex-wrap items-center gap-1.5 pe-10"
      :class="props.to && '[--coarse-hit-gap-y:8px]'"
      :aria-label="props.to ? texts.badges : texts.headerBadges"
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
            :is-focusable="!!subjectHelp"
            :class="subjectHelp && ['relative', CoarseHitArea.After]"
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
    <ContentSourceImage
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
      @load="drawnImage = image"
      @error="failedImage = true"
    />
    <PhotoGallery v-else-if="!props.to && photos.length" :images="photos" :is-muted="removed" fixed-height />
    <div v-else class="absolute end-4 top-1/2 -z-10 -translate-y-1/2 opacity-35" aria-hidden="true">
      <ContentSourceIcon
        :platform-instance-type="props.source.platformInstanceType"
        :favicon-url="props.source.faviconUrl"
        :size="Size.Lg"
        bare
        decorative
      />
    </div>
    <div v-if="props.to" class="relative isolate grid min-w-0 gap-2">
      <div
        class="pointer-events-none absolute -inset-x-4 -top-8 -bottom-4 -z-10"
        :class="OverMediaStyle.Fade"
        aria-hidden="true"
        v-bind="{ 'data-media-fade': '' }"
      ></div>
      <ConsoleLink
        :to="props.to"
        class="outline-none after:absolute after:-inset-[100rem] after:content-['']"
        :class="props.listing ? 'block h-0' : 'line-clamp-2 text-start text-sm font-semibold'"
        v-bind="{
          'data-processed-link': '',
          'aria-label': props.listing ? props.post.title || texts.openListing : undefined,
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
          :removed-at="props.post.goneAt"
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
          {{ texts.removed }}
        </InertPill>
      </div>
    </div>
    <OpenOriginalButton
      v-if="original"
      :href="original"
      :label="props.to ? texts.openOriginal : texts.openOriginalOf(props.post.title)"
      :suspect="props.post.status === PostStatus.Suspect"
      class="absolute top-3 right-3 z-20"
    />
  </header>
</template>
