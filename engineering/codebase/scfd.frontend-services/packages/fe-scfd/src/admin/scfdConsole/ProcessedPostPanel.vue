<script setup lang="ts">
import { computed, onScopeDispose, shallowRef, watch } from 'vue';
import { ArrowUpRight } from 'lucide-vue-next';
import { MapLinks } from '@wod-sdk-beta/fe/domain/maps';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { CoarseHitArea, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { EmptyState, InertPillVariant, InertPill } from '@wod-sdk-beta/fe/presentation/display';
import {
  type ContentSourcePostModel,
  type ContentSourceProcessedPostDetailsModel,
  PostStatus,
  ExtractionStatus,
  ExtractionUseCaseType,
  PlatformInstanceType,
  ProcessingPassType,
} from '../../contracts';

import BackLink from './BackLink.vue';
import { wordsOfCode } from './CodeWords';
import ConsoleLink from './ConsoleLink.vue';
import { consoleTexts } from './ConsoleLanguage';
import { createLatestRead, createReadSlot } from './ConsoleRead';
import { eventKindIconOf } from './EventKindIcons';

import ParkedPassPill from './ParkedPassPill.vue';
import PillIcon from './PillIcon.vue';
import PostCardDates from './PostCardDates.vue';
import ProcessedPostHeader from './ProcessedPostHeader.vue';
import ProcessingPasses from './ProcessingPasses.vue';
import { useScfdConsole } from './ScfdConsole';
import { useLanguageRead } from './UseLanguageRead';

import { failureReasonWords, passStatusWords, PassWords } from './ProcessingPassWords';
import { certaintyTone, certaintyWords, subjectTypeWords, tagFlagLabel } from './TagWords';
import { extractionRows } from './ExtractionRowWords';

import { languageName, UndeterminedLanguage } from './ContentSourceSections';

import { webUrlOf } from './WebAddresses';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';

import { Glyph } from './PostGlyphs';

import { PlaceKind } from './PlaceKind';

import { ContentSourceTab } from './ContentSourceTab';

import { ExtractionFieldKey } from './ExtractionFieldKey';

/** One post as the AI passes read it, in full: tags, extraction, each processing pass and the links to the post. */
defineOptions({ name: 'ProcessedPostPanel' });
const props = defineProps<{ contentSourceId: string; postId: string }>();
const session = useScfdConsole();
const texts = computed(() => consoleTexts().processing);
const source = computed(() => session.overviewOf(props.contentSourceId));
const headerContentSource = computed(
  () => source.value ?? { contentSourceId: props.contentSourceId, platformInstanceType: PlatformInstanceType.Other },
);
const {
  data: details,
  state,
  land,
  reset,
} = createReadSlot<ContentSourceProcessedPostDetailsModel | undefined>(undefined, { canBeMissing: true });
const captured = shallowRef<ContentSourcePostModel>();
/** Whether the captured post, which holds every image, could not be read. */
const capturedFailed = shallowRef(false);

const read = createLatestRead(async (signal) => {
  relabel.cancel();
  reset();
  captured.value = undefined;
  capturedFailed.value = false;
  session.pageTitle.value = undefined;
  const { contentSourceId, postId } = props;
  await land(signal, async () => {
    const [post, posts] = await Promise.all([
      session.readContentSourceProcessedPost(contentSourceId, postId, signal),
      session.queryContentSourcePosts(contentSourceId, { postId, limit: 1 }, signal),
    ]);
    if (post.ok && !signal.aborted) {
      session.pageTitle.value = post.value.post.title;
      if (posts.ok) captured.value = posts.value.items.find((item) => item.postId === postId);
      capturedFailed.value = !posts.ok;
    }
    return post;
  });
});
/** Reads the post's labels in the next language; the one on screen stays until they land. */
const relabel = createLatestRead(async (signal) => {
  if (!details.value) return;
  const result = await session.readContentSourceProcessedPost(props.contentSourceId, props.postId, signal);
  if (signal.aborted) return;
  if (result.ok) details.value = result.value;
  else session.reportReadFailure(consoleTexts().shared.notRefreshed(texts.value.read.post), result.failure);
});
watch(() => [props.contentSourceId, props.postId], read.start, { immediate: true });
useLanguageRead(relabel.start);
onScopeDispose(() => {
  read.cancel();
  relabel.cancel();
  session.pageTitle.value = undefined;
});

const post = computed(() => details.value?.post);
const imageUrls = computed(() =>
  captured.value?.imageUrls?.length
    ? captured.value.imageUrls
    : captured.value?.imageUrl
      ? [captured.value.imageUrl]
      : undefined,
);
const tags = computed(() => post.value?.tags);
const extraction = computed(() => post.value?.extraction);
const formatIcon = computed(() => eventKindIconOf(extraction.value?.event?.formatType));
const primary = computed(() => tags.value?.domains.find((domain) => domain.isPrimary));
const otherDomains = computed(() => tags.value?.domains.filter((domain) => !domain.isPrimary) ?? []);
const extracted = computed(() =>
  extraction.value ? extractionRows(extraction.value, details.value?.evidence ?? []) : undefined,
);
const extractionLabel = computed(() => PassWords[extraction.value?.useCaseType ?? ExtractionUseCaseType.ExtractEvent]);
const removed = computed(() => post.value?.status === PostStatus.Gone);
const original = computed(() => (removed.value ? undefined : webUrlOf(post.value?.url)));
/** The English title the tagging pass wrote, unless it only repeats the post's own title. */
const titleEn = computed(() =>
  tags.value?.titleEn && tags.value.titleEn.trim().toLowerCase() !== post.value?.title.trim().toLowerCase()
    ? tags.value.titleEn
    : undefined,
);
const postLanguage = computed(() => (post.value?.language !== UndeterminedLanguage ? post.value?.language : undefined));

const SectionClass = 'min-w-0 rounded-2xl border border-border bg-card p-5';
const TermClass = 'text-xs text-muted-foreground';
const LinkClass = `relative inline-flex h-9 items-center gap-1.5 rounded-lg border border-border bg-card px-3 text-sm font-medium hover:bg-muted ${CoarseHitArea.After} ${FocusRing.Default}`;
</script>

<template>
  <div class="@container flex min-w-0 flex-col gap-5" role="region" :aria-label="texts.page.title">
    <BackLink
      :to="{ kind: PlaceKind.Source, id: props.contentSourceId, tab: ContentSourceTab.Processed }"
      :label="texts.page.back(source?.name)"
    />

    <header
      v-if="post && tags"
      class="flex flex-wrap items-start justify-between gap-4"
      v-bind="{ 'data-post-title': '' }"
    >
      <div class="flex min-w-0 grow basis-64 flex-col gap-3">
        <div class="grid min-w-0 gap-0.5">
          <h1 class="text-2xl font-semibold tracking-tight wrap-anywhere">{{ post.title }}</h1>
          <p v-if="titleEn" class="text-sm text-muted-foreground">{{ titleEn }}</p>
        </div>
        <div
          class="flex flex-wrap items-center gap-1.5 text-xs text-muted-foreground"
          v-bind="{ 'data-post-metadata': '' }"
        >
          <PostCardDates
            :posted-at="post.postedAt"
            :collected-at="post.firstSeenAt"
            :removed-at="post.goneAt"
            :variant="InertPillVariant.Outline"
          />
          <span v-if="postLanguage" class="inline-flex items-center gap-1" v-bind="{ 'data-post-language': '' }">
            <PillIcon :name="Glyph.Language" />
            {{ texts.page.language(languageName(postLanguage)) }}
          </span>
          <InertPill v-if="removed" :variant="InertPillVariant.Outline" v-bind="{ 'data-post-removed': '' }">
            <template #leading><PillIcon :name="Glyph.Deleted" /></template>
            {{ texts.card.removed }}
          </InertPill>
        </div>
      </div>
    </header>

    <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
      {{ texts.page.loading }}
    </p>
    <div v-else-if="state === ReadState.Unavailable" class="flex flex-wrap items-center gap-x-4 gap-y-2">
      <ReadFailure :what="texts.read.post" :state="state" :retry="read.start" />
      <ConsoleLink
        :to="{ kind: PlaceKind.Source, id: props.contentSourceId, tab: ContentSourceTab.Posts, post: props.postId }"
        class="text-sm text-primary hover:underline"
      >
        {{ texts.page.openPost }}
      </ConsoleLink>
    </div>
    <div v-else-if="state === ReadState.Missing" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState :title="texts.page.missing" :description="texts.page.missingHint">
        <template #actions>
          <ConsoleLink
            :to="{ kind: PlaceKind.Source, id: props.contentSourceId, tab: ContentSourceTab.Posts, post: props.postId }"
            class="text-sm text-primary hover:underline"
          >
            {{ texts.page.openPost }}
          </ConsoleLink>
        </template>
      </EmptyState>
    </div>
    <div
      v-else-if="post && tags"
      class="grid min-w-0 items-start gap-5 @5xl:grid-cols-[minmax(0,1fr)_22rem] @5xl:grid-rows-[auto_1fr]"
    >
      <div
        class="min-w-0 overflow-hidden rounded-2xl border border-border bg-card @5xl:col-start-1"
        :aria-label="texts.page.header"
        role="group"
      >
        <ProcessedPostHeader :source="headerContentSource" :post="post" :image-urls="imageUrls" />
        <ReadFailure
          v-if="capturedFailed"
          :what="texts.read.captured"
          :state="ReadState.Unavailable"
          :retry="read.start"
          class="p-4"
        />
      </div>

      <div
        class="grid min-w-0 items-start gap-5 @2xl:grid-cols-2 @5xl:col-start-2 @5xl:row-span-2 @5xl:row-start-1 @5xl:grid-cols-1"
        v-bind="{ 'data-processed-side': '' }"
      >
        <section :aria-label="texts.tags.title" :class="SectionClass">
          <div class="flex flex-wrap items-center gap-2">
            <h2 class="text-lg font-semibold">{{ texts.tags.title }}</h2>
            <ParkedPassPill
              v-if="tags.isParked"
              :post-id="props.postId"
              :pass-type="ProcessingPassType.PostTags"
              :status="tags.status"
              :failure-count="tags.failureCount"
              :error-type="tags.errorType"
            />
          </div>
          <p v-if="tags.status !== ExtractionStatus.Done" class="mt-3 text-sm text-destructive" role="status">
            {{ texts.card.taggingState(passStatusWords(tags.status)) }}
            <template v-if="tags.errorType">· {{ failureReasonWords(tags.errorType) }}</template>
          </p>
          <template v-else>
            <dl class="mt-3 grid gap-3 text-sm">
              <div class="flex flex-wrap gap-x-8 gap-y-3">
                <div>
                  <dt :class="TermClass">{{ texts.tagFields.subjectType }}</dt>
                  <dd class="mt-1">
                    <InertPill :variant="InertPillVariant.Info">{{ subjectTypeWords(tags.subjectType) }}</InertPill>
                  </dd>
                </div>
                <div v-if="tags.timeframeType">
                  <dt :class="TermClass">{{ texts.tagFields.timeframe }}</dt>
                  <dd class="mt-1">
                    <InertPill :variant="InertPillVariant.Dashed">
                      {{ wordsOfCode(texts.timeframes, tags.timeframeType) }}
                    </InertPill>
                  </dd>
                </div>
                <div v-if="typeof tags.confidence === 'number'">
                  <dt :class="TermClass">{{ texts.tags.confidence }}</dt>
                  <dd class="mt-1 font-medium">{{ Math.round(tags.confidence * 100) }}%</dd>
                </div>
              </div>
              <div v-if="primary">
                <dt :class="TermClass">{{ texts.tags.primaryDomain }}</dt>
                <dd class="mt-1 grid min-w-0 justify-items-start gap-1">
                  <InertPill :variant="InertPillVariant.Outline" is-shrinkable>{{ primary.label }}</InertPill>
                  <span class="font-mono text-xs break-all text-muted-foreground">{{ primary.key }}</span>
                </dd>
              </div>
              <div v-if="otherDomains.length">
                <dt :class="TermClass">{{ texts.tags.otherDomains }}</dt>
                <dd class="mt-1">
                  <ul class="flex min-w-0 flex-wrap gap-1.5" :aria-label="texts.tags.otherDomains">
                    <li v-for="domain in otherDomains" :key="domain.key" class="flex">
                      <InertPill is-shrinkable v-bind="{ title: domain.key }">{{ domain.label }}</InertPill>
                    </li>
                  </ul>
                </dd>
              </div>
              <div v-if="tags.topics.length">
                <dt :class="TermClass">{{ texts.tagFields.topics }}</dt>
                <dd class="mt-1">
                  <ul class="flex min-w-0 flex-wrap gap-1.5" :aria-label="texts.tagFields.topics">
                    <li v-for="topic in tags.topics" :key="topic" class="flex">
                      <InertPill :variant="InertPillVariant.Dashed" is-shrinkable>{{ `#${topic}` }}</InertPill>
                    </li>
                  </ul>
                </dd>
              </div>
              <div v-if="tags.about">
                <dt :class="TermClass">{{ texts.tagFields.about }}</dt>
                <dd class="mt-0.5 break-words">{{ tags.about }}</dd>
              </div>
            </dl>
            <p v-if="!tags.isCurrent" class="mt-3">
              <InertPill :variant="InertPillVariant.Warning">{{ texts.tags.earlierText }}</InertPill>
            </p>
            <ul v-if="tags.flags.length" class="mt-3 grid gap-2" :aria-label="texts.tags.unsure">
              <li v-for="flag in tags.flags" :key="flag.field" class="grid justify-items-start gap-1 text-xs">
                <InertPill :variant="InertPillVariant.Warning">{{ `? ${tagFlagLabel(flag.field)}` }}</InertPill>
                <span class="min-w-0 break-words">
                  {{ flag.reason }}
                  <template v-if="flag.proposed">{{ `→ ${flag.proposed}` }}</template>
                </span>
              </li>
            </ul>
          </template>
        </section>

        <section :aria-label="texts.page.links" :class="SectionClass">
          <h2 class="text-lg font-semibold">{{ texts.page.links }}</h2>
          <div class="mt-3 flex flex-wrap items-center gap-3">
            <ConsoleLink
              :to="{
                kind: PlaceKind.Source,
                id: props.contentSourceId,
                tab: ContentSourceTab.Posts,
                post: props.postId,
              }"
              :class="LinkClass"
            >
              {{ texts.page.postLink }}
            </ConsoleLink>
            <a v-if="original" :href="original" target="_blank" rel="noopener noreferrer" :class="LinkClass">
              {{ texts.page.originalLink }}
              <Icon :icon="ArrowUpRight" :size="14" />
            </a>
          </div>
        </section>
      </div>

      <div class="@container/main grid min-w-0 gap-5 @5xl:col-start-1">
        <section v-if="extraction && extracted" :aria-label="extractionLabel" :class="SectionClass">
          <div class="flex flex-wrap items-center gap-2">
            <h2 class="text-lg font-semibold">{{ texts.extraction.title }}</h2>
            <InertPill v-if="extraction.roleType" :variant="InertPillVariant.Neutral" v-bind="{ 'data-role': '' }">
              {{ wordsOfCode(consoleTexts().subjects.roles, extraction.roleType) }}
            </InertPill>
            <template v-if="extraction.status !== ExtractionStatus.Done">
              <InertPill :variant="InertPillVariant.Warning" v-bind="{ 'data-status': '' }">
                {{ passStatusWords(extraction.status) }}
              </InertPill>
              <span v-if="extraction.errorType" class="text-sm text-muted-foreground">
                {{ failureReasonWords(extraction.errorType) }}
              </span>
            </template>
            <ParkedPassPill
              v-if="extraction.isParked"
              :post-id="props.postId"
              :pass-type="extraction.useCaseType"
              :status="extraction.status"
              :failure-count="extraction.failureCount"
              :error-type="extraction.errorType"
            />
          </div>
          <ul v-if="extracted.rows.length" class="mt-2 divide-y divide-border" :aria-label="texts.extraction.fields">
            <li
              v-for="row in extracted.rows"
              :key="row.key"
              class="grid gap-1 py-3 @lg/main:grid-cols-[10rem_minmax(0,1fr)] @lg/main:gap-x-4"
              v-bind="{ 'data-field': row.key }"
            >
              <span class="text-sm text-muted-foreground">{{ row.label }}</span>
              <div class="grid min-w-0 gap-1.5">
                <p class="flex flex-wrap items-center gap-2 text-sm font-semibold">
                  <Icon
                    v-if="row.key === ExtractionFieldKey.Format && formatIcon"
                    :icon="formatIcon"
                    :size="13"
                    class="shrink-0"
                  />
                  <span class="min-w-0 break-words">{{ row.value }}</span>
                  <MapLinks
                    v-if="row.key === ExtractionFieldKey.Place || row.key === ExtractionFieldKey.Location"
                    :query="row.value"
                  />
                  <InertPill
                    v-if="row.certainty"
                    :variant="certaintyTone(row.certainty)"
                    v-bind="{ 'data-certainty': '' }"
                  >
                    {{ certaintyWords(row.certainty) }}
                  </InertPill>
                </p>
                <p
                  v-for="flag in row.flags"
                  :key="flag.field"
                  class="flex flex-wrap items-center gap-2 text-xs"
                  v-bind="{ 'data-flag': flag.field }"
                >
                  <InertPill :variant="InertPillVariant.Warning">{{ texts.extraction.unsure }}</InertPill>
                  <span class="min-w-0 break-words">
                    {{ flag.reason }}
                    <template v-if="flag.proposed">{{ `→ ${flag.proposed}` }}</template>
                  </span>
                </p>
                <blockquote
                  v-for="quote in row.quotes"
                  :key="quote"
                  class="border-s-2 border-border ps-3 text-sm break-words text-muted-foreground italic"
                  v-bind="{ 'data-evidence': '' }"
                >
                  {{ texts.extraction.quoted(quote) }}
                </blockquote>
              </div>
            </li>
          </ul>
          <div v-if="extracted.strayFlags.length" class="mt-3 border-t border-border pt-3">
            <h3 class="text-sm text-muted-foreground">{{ texts.extraction.otherUnsure }}</h3>
            <ul
              class="mt-2 grid gap-x-4 gap-y-2 text-xs @lg/main:grid-cols-[minmax(0,14rem)_minmax(0,1fr)]"
              :aria-label="texts.extraction.otherUnsure"
            >
              <li
                v-for="flag in extracted.strayFlags"
                :key="flag.field"
                class="grid justify-items-start gap-1 @lg/main:col-span-2 @lg/main:grid-cols-subgrid @lg/main:items-start"
              >
                <InertPill :variant="InertPillVariant.Warning" is-shrinkable>{{ `? ${flag.field}` }}</InertPill>
                <span class="min-w-0 break-words">
                  {{ flag.reason }}
                  <template v-if="flag.proposed">{{ `→ ${flag.proposed}` }}</template>
                </span>
              </li>
            </ul>
          </div>
        </section>

        <ProcessingPasses
          :content-source-id="props.contentSourceId"
          :post-id="props.postId"
          :passes="details?.passes ?? []"
        />
      </div>
    </div>
  </div>
</template>
