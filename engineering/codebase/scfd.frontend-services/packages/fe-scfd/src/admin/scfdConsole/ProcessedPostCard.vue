<script setup lang="ts">
import { computed } from 'vue';
import { Calendar, MapPin } from 'lucide-vue-next';
import { MapLinks } from '@wod-sdk-beta/fe/domain/maps';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { InertPill, InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import {
  type ListingCardSummary,
  type ContentSourceOverviewModel,
  type ContentSourceProcessedPostModel,
  SubjectType,
  ExtractionStatus,
  ExtractionUseCaseType,
  ProcessingPassType,
} from '../../contracts';
import { wordsOfCode } from './CodeWords';
import { consoleTexts } from './ConsoleLanguage';
import { eventKindIconOf } from './EventKindIcons';
import ParkedPassPill from './ParkedPassPill.vue';
import PillIcon from './PillIcon.vue';
import ProcessedPostHeader from './ProcessedPostHeader.vue';
import { type GlyphName, Glyph } from './PostGlyphs';
import { eventLines } from './EventWords';
import { failureReasonWords, passStatusWords, PassWords } from './ProcessingPassWords';
import { unsureFlags } from './TagWords';
import { Size } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { LineKey } from './LineKey';
import { ExtendedPlacement } from '../../to-extract/foundation/primitives/anchoredPositioner/ExtendedPlacement';

/** Opens the processed detail from the whole card; a listing shows its property facts on the cover. */
defineOptions({ name: 'ProcessedPostCard' });
const props = defineProps<{
  source: Pick<ContentSourceOverviewModel, 'contentSourceId' | 'platformInstanceType' | 'faviconUrl'>;
  post: ContentSourceProcessedPostModel;
}>();

const texts = computed(() => consoleTexts().processing);
const tags = computed(() => props.post.tags);
const extraction = computed(() => props.post.extraction);
const formatIcon = computed(() => eventKindIconOf(extraction.value?.event?.formatType));
const flags = computed(() => unsureFlags(tags.value, extraction.value));
const flagNames = computed(() => flags.value.map((flag) => texts.value.card.unsureField(flag.field)).join(', '));
const listing = computed<ListingCardSummary | undefined>(() => {
  const value = extraction.value?.status === ExtractionStatus.Done ? extraction.value.listing : undefined;
  if (!value && tags.value.subjectType !== SubjectType.Listing && props.post.type !== SubjectType.Listing)
    return undefined;
  return {
    propertyType: value?.propertyType,
    space: value?.space,
    transactionType: value?.offerType,
    price: value?.price,
    periodType: value?.price?.label,
    rooms: value?.rooms,
    totalAreaM2: value?.areaM2,
    floor: value?.floor,
    buildingFloors: value?.buildingFloors,
    district: value?.district,
    city: value?.city,
  };
});
/** The passes SCFD gave up on, as their pills take them. */
const parked = computed(() => {
  const passes = [
    { passType: ProcessingPassType.PostTags, pass: tags.value },
    ...(extraction.value ? [{ passType: extraction.value.useCaseType, pass: extraction.value }] : []),
  ];
  return passes
    .filter(({ pass }) => pass.isParked)
    .map(({ passType, pass: { status, failureCount, errorType } }) => ({
      postId: props.post.postId,
      passType,
      status,
      failureCount,
      errorType,
    }));
});
/** Whether a given-up pass, a role, a failed status or unsure flags are noted above the summary. */
const hasNotes = computed(() => {
  if (parked.value.length) return true;
  const value = extraction.value;
  return !!value && (!!value.roleType || value.status !== ExtractionStatus.Done || flags.value.length > 0);
});
const summary = computed(() => {
  const value = extraction.value;
  if (!value || value.status !== ExtractionStatus.Done) return [];
  if (value.event) return eventLines(value.event);
  return [];
});
const place = computed(
  () => ({ kind: PlaceKind.Source, id: props.source.contentSourceId, processed: props.post.postId }) as const,
);
const extractionLabel = computed(() => PassWords[extraction.value?.useCaseType ?? ExtractionUseCaseType.ExtractEvent]);

/** The glyph in front of each summary line; the dates and the place draw their own icons. */
const LineGlyphs: Partial<Record<LineKey, GlyphName>> = {
  [LineKey.Name]: Glyph.Event,
  [LineKey.Terms]: Glyph.Offer,
  [LineKey.Languages]: Glyph.Language,
};

/** The lines whose text may wrap instead of truncating. */
const WrappingLines: readonly LineKey[] = [LineKey.Dates, LineKey.Languages];
</script>

<template>
  <article
    class="isolate flex min-w-0 flex-col overflow-hidden rounded-2xl border border-border bg-card hover:border-primary/40 has-[a[data-processed-link]:focus-visible]:outline-2 has-[a[data-processed-link]:focus-visible]:outline-offset-2 has-[a[data-processed-link]:focus-visible]:outline-ring"
  >
    <ProcessedPostHeader :source="props.source" :post="props.post" :to="place" :listing="listing">
      <template v-if="listing" #listingStatus>
        <li v-for="pass in parked" :key="pass.passType" class="flex">
          <ParkedPassPill v-bind="pass" :variant="InertPillVariant.Tint" :size="Size.Md" />
        </li>
        <li v-if="extraction && extraction.status !== ExtractionStatus.Done && !extraction.isParked" class="flex">
          <Tooltip
            :content="
              extraction.errorType ? failureReasonWords(extraction.errorType) : passStatusWords(extraction.status)
            "
            :open-delay="150"
          >
            <InertPill :variant="InertPillVariant.Tint" :size="Size.Md" is-focusable class="shrink-0">
              {{ passStatusWords(extraction.status) }}
            </InertPill>
          </Tooltip>
        </li>
        <li v-else-if="flags.length" class="flex">
          <Tooltip :content="flagNames" :open-delay="150">
            <InertPill
              :variant="InertPillVariant.Tint"
              :size="Size.Md"
              is-focusable
              class="shrink-0"
              v-bind="{ 'aria-label': texts.card.unsureNames(flags.length, flagNames) }"
            >
              {{ `? ${flags.length}` }}
            </InertPill>
          </Tooltip>
        </li>
      </template>
    </ProcessedPostHeader>

    <section
      v-if="!listing && (hasNotes || summary.length)"
      class="m-4 grid gap-1.5 rounded-xl bg-muted/50 px-3 py-2.5 text-xs"
      :aria-label="extraction ? extractionLabel : texts.card.tagging"
    >
      <p
        v-if="hasNotes"
        class="flex flex-wrap items-center gap-x-1.5 gap-y-1 text-xs font-semibold text-muted-foreground"
      >
        <span v-if="extraction?.roleType">{{ wordsOfCode(consoleTexts().subjects.roles, extraction.roleType) }}</span>
        <template v-if="extraction && extraction.status !== ExtractionStatus.Done">
          <InertPill :variant="InertPillVariant.Warning" :size="Size.Md" is-outlined class="shrink-0">
            {{ passStatusWords(extraction.status) }}
          </InertPill>
          <span v-if="extraction.errorType" class="font-normal">{{ failureReasonWords(extraction.errorType) }}</span>
        </template>
        <ParkedPassPill v-for="pass in parked" :key="pass.passType" v-bind="pass" :size="Size.Md" />
        <Tooltip v-if="flags.length" :open-delay="150" :placement="ExtendedPlacement.TopEnd">
          <InertPill
            :variant="InertPillVariant.Warning"
            :size="Size.Md"
            is-outlined
            is-focusable
            class="relative z-10 ms-auto shrink-0"
            v-bind="{ role: 'img', 'aria-label': texts.card.unsureNames(flags.length, flagNames) }"
          >
            {{ `? ${texts.card.unsureCount(flags.length)}` }}
          </InertPill>
          <template #content>
            <span class="grid max-w-72 gap-1 text-xs leading-4">
              <span v-for="flag in flags" :key="flag.field" class="grid">
                <span class="font-semibold">{{ texts.card.unsureField(flag.field) }}</span>
                <span>
                  {{ flag.reason }}
                  <template v-if="flag.proposed">{{ `→ ${flag.proposed}` }}</template>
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
            v-if="line.key === LineKey.Terms && formatIcon"
            :icon="formatIcon"
            :size="13"
            class="shrink-0 text-muted-foreground"
          />
          <Icon
            v-else-if="line.key === LineKey.Dates"
            :icon="Calendar"
            :size="12"
            class="shrink-0 text-muted-foreground"
          />
          <Icon
            v-else-if="line.key === LineKey.Place"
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
            :class="WrappingLines.includes(line.key) ? 'break-words' : 'truncate'"
            :title="line.text"
          >
            {{ line.text }}
          </span>
        </span>
        <MapLinks v-if="line.key === LineKey.Place" :query="line.text" class="shrink-0" />
      </p>
    </section>
  </article>
</template>
