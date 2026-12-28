<script setup lang="ts">
import { computed, onScopeDispose, shallowRef, watch } from 'vue';
import { ArrowUpRight } from 'lucide-vue-next';
import { MapLinks } from '@wod-sdk-beta/fe/domain/maps';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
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
import ConsoleLink from './ConsoleLink.vue';
import { eventKindIconOf } from './EventKindIcons';

import ParkedPassPill from './ParkedPassPill.vue';
import PillIcon from './PillIcon.vue';
import PostCardDates from './PostCardDates.vue';
import ProcessedPostHeader from './ProcessedPostHeader.vue';
import ProcessingPasses from './ProcessingPasses.vue';
import { useScfdConsole } from './ScfdConsole';

import { certaintyTone, subjectTypeWords, tagFlagLabel } from './TagWords';
import { extractionRows } from './ExtractionRowWords';

import { languageName, UndeterminedLanguage } from './ContentSourceSections';

import { webUrlOf } from './WebAddresses';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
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
const source = computed(() => session.overviewOf(props.contentSourceId));
const headerContentSource = computed(
  () => source.value ?? { contentSourceId: props.contentSourceId, platformInstanceType: PlatformInstanceType.Other },
);
const details = shallowRef<ContentSourceProcessedPostDetailsModel>();
const captured = shallowRef<ContentSourcePostModel>();
/** Whether the captured post, which holds every image, could not be read. */
const capturedFailed = shallowRef(false);
const state = shallowRef<ReadState>(ReadState.Loading);
let read: AbortController | null = null;

async function load() {
  read?.abort();
  const controller = new AbortController();
  read = controller;
  state.value = ReadState.Loading;
  details.value = undefined;
  captured.value = undefined;
  capturedFailed.value = false;
  session.pageTitle.value = undefined;
  const { contentSourceId, postId } = props;
  const [result, posts] = await Promise.all([
    session.readContentSourceProcessedPost(contentSourceId, postId, controller.signal),
    session.queryContentSourcePosts(contentSourceId, { postId, limit: 1 }, controller.signal),
  ]);
  if (controller.signal.aborted) return;
  if (!result.ok) {
    state.value = result.failure.status === HttpStatus.NotFound ? ReadState.Missing : ReadState.Unavailable;
    return;
  }
  state.value = ReadState.Ready;
  if (posts.ok) captured.value = posts.value.items.find((item) => item.postId === postId);
  capturedFailed.value = !posts.ok;
  details.value = result.value;
  session.pageTitle.value = result.value.post.title;
}
watch(() => [props.contentSourceId, props.postId], load, { immediate: true });
onScopeDispose(() => {
  read?.abort();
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
const extractionLabel = computed(() =>
  extraction.value?.useCaseType === ExtractionUseCaseType.ExtractListing ? 'Listing extraction' : 'Event extraction',
);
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
const LinkClass = `inline-flex h-9 items-center gap-1.5 rounded-lg border border-border bg-card px-3 text-sm font-medium hover:bg-muted ${FocusRing.Default}`;
</script>

<template>
  <div class="@container flex min-w-0 flex-col gap-5" role="region" aria-label="Processed post">
    <BackLink
      :to="{ kind: PlaceKind.Source, id: props.contentSourceId, tab: ContentSourceTab.Processed }"
      :label="`Processed posts of ${source?.name ?? 'the source'}`"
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
            Post language · {{ languageName(postLanguage) }}
          </span>
          <InertPill v-if="removed" :variant="InertPillVariant.Outline" v-bind="{ 'data-post-removed': '' }">
            <template #leading><PillIcon :name="Glyph.Deleted" /></template>
            removed
          </InertPill>
        </div>
      </div>
    </header>

    <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
      Reading the processed post…
    </p>
    <div v-else-if="state === ReadState.Unavailable" class="flex flex-wrap items-center gap-x-4 gap-y-2">
      <ReadFailure what="This processed post" :state="state" :retry="load" />
      <ConsoleLink
        :to="{ kind: PlaceKind.Source, id: props.contentSourceId, tab: ContentSourceTab.Posts, post: props.postId }"
        class="text-sm text-primary hover:underline"
      >
        Open the post
      </ConsoleLink>
    </div>
    <div v-else-if="state === ReadState.Missing" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState title="This post is not processed yet" description="No AI pass has read it.">
        <template #actions>
          <ConsoleLink
            :to="{ kind: PlaceKind.Source, id: props.contentSourceId, tab: ContentSourceTab.Posts, post: props.postId }"
            class="text-sm text-primary hover:underline"
          >
            Open the post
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
        aria-label="Post header"
        role="group"
      >
        <ProcessedPostHeader :source="headerContentSource" :post="post" :image-urls="imageUrls" />
        <ReadFailure
          v-if="capturedFailed"
          what="The captured post and its images"
          :state="ReadState.Unavailable"
          :retry="load"
          class="p-4"
        />
      </div>

      <div
        class="grid min-w-0 items-start gap-5 @2xl:grid-cols-2 @5xl:col-start-2 @5xl:row-span-2 @5xl:row-start-1 @5xl:grid-cols-1"
        v-bind="{ 'data-processed-side': '' }"
      >
        <section aria-label="Tags" :class="SectionClass">
          <div class="flex flex-wrap items-center gap-2">
            <h2 class="text-lg font-semibold">Tags</h2>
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
            Tagging {{ tags.status }}
            <template v-if="tags.errorType">· {{ tags.errorType }}</template>
          </p>
          <template v-else>
            <dl class="mt-3 grid gap-3 text-sm">
              <div class="flex flex-wrap gap-x-8 gap-y-3">
                <div>
                  <dt :class="TermClass">Subject type</dt>
                  <dd class="mt-1">
                    <InertPill :variant="InertPillVariant.Info">{{ subjectTypeWords(tags.subjectType) }}</InertPill>
                  </dd>
                </div>
                <div v-if="tags.timeframeType">
                  <dt :class="TermClass">Timeframe</dt>
                  <dd class="mt-1">
                    <InertPill :variant="InertPillVariant.Dashed">{{ tags.timeframeType }}</InertPill>
                  </dd>
                </div>
                <div v-if="typeof tags.confidence === 'number'">
                  <dt :class="TermClass">Confidence</dt>
                  <dd class="mt-1 font-medium">{{ Math.round(tags.confidence * 100) }}%</dd>
                </div>
              </div>
              <div v-if="primary">
                <dt :class="TermClass">Primary domain</dt>
                <dd class="mt-1 grid min-w-0 justify-items-start gap-1">
                  <InertPill :variant="InertPillVariant.Outline" is-shrinkable>{{ primary.label }}</InertPill>
                  <span class="font-mono text-xs break-all text-muted-foreground">{{ primary.key }}</span>
                </dd>
              </div>
              <div v-if="otherDomains.length">
                <dt :class="TermClass">Other domains</dt>
                <dd class="mt-1">
                  <ul class="flex min-w-0 flex-wrap gap-1.5" aria-label="Other domains">
                    <li v-for="domain in otherDomains" :key="domain.key" class="flex">
                      <InertPill is-shrinkable v-bind="{ title: domain.key }">{{ domain.label }}</InertPill>
                    </li>
                  </ul>
                </dd>
              </div>
              <div v-if="tags.topics.length">
                <dt :class="TermClass">Topics</dt>
                <dd class="mt-1">
                  <ul class="flex min-w-0 flex-wrap gap-1.5" aria-label="Topics">
                    <li v-for="topic in tags.topics" :key="topic" class="flex">
                      <InertPill :variant="InertPillVariant.Dashed" is-shrinkable>#{{ topic }}</InertPill>
                    </li>
                  </ul>
                </dd>
              </div>
              <div v-if="tags.about">
                <dt :class="TermClass">About</dt>
                <dd class="mt-0.5 break-words">{{ tags.about }}</dd>
              </div>
            </dl>
            <p v-if="!tags.isCurrent" class="mt-3">
              <InertPill :variant="InertPillVariant.Warning">tags from an earlier text</InertPill>
            </p>
            <ul v-if="tags.flags.length" class="mt-3 grid gap-2" aria-label="Unsure tags">
              <li v-for="flag in tags.flags" :key="flag.field" class="grid justify-items-start gap-1 text-xs">
                <InertPill :variant="InertPillVariant.Warning">? {{ tagFlagLabel(flag.field) }}</InertPill>
                <span class="min-w-0 break-words">
                  {{ flag.reason }}
                  <template v-if="flag.proposed">→ {{ flag.proposed }}</template>
                </span>
              </li>
            </ul>
          </template>
        </section>

        <section aria-label="Links" :class="SectionClass">
          <h2 class="text-lg font-semibold">Links</h2>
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
              Open post
            </ConsoleLink>
            <a v-if="original" :href="original" target="_blank" rel="noopener noreferrer" :class="LinkClass">
              Open original
              <Icon :icon="ArrowUpRight" :size="14" />
            </a>
          </div>
        </section>
      </div>

      <div class="@container/main grid min-w-0 gap-5 @5xl:col-start-1">
        <section v-if="extraction && extracted" :aria-label="extractionLabel" :class="SectionClass">
          <div class="flex flex-wrap items-center gap-2">
            <h2 class="text-lg font-semibold">Extraction</h2>
            <InertPill v-if="extraction.roleType" :variant="InertPillVariant.Neutral" v-bind="{ 'data-role': '' }">
              {{ extraction.roleType }}
            </InertPill>
            <template v-if="extraction.status !== ExtractionStatus.Done">
              <InertPill :variant="InertPillVariant.Warning" v-bind="{ 'data-status': '' }">
                {{ extraction.status }}
              </InertPill>
              <span v-if="extraction.errorType" class="text-sm text-muted-foreground">{{ extraction.errorType }}</span>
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
          <ul v-if="extracted.rows.length" class="mt-2 divide-y divide-border" aria-label="Extracted fields">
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
                    {{ row.certainty }}
                  </InertPill>
                </p>
                <p
                  v-for="flag in row.flags"
                  :key="flag.field"
                  class="flex flex-wrap items-center gap-2 text-xs"
                  v-bind="{ 'data-flag': flag.field }"
                >
                  <InertPill :variant="InertPillVariant.Warning">? unsure</InertPill>
                  <span class="min-w-0 break-words">
                    {{ flag.reason }}
                    <template v-if="flag.proposed">→ {{ flag.proposed }}</template>
                  </span>
                </p>
                <blockquote
                  v-for="quote in row.quotes"
                  :key="quote"
                  class="border-s-2 border-border ps-3 text-sm break-words text-muted-foreground italic"
                  v-bind="{ 'data-evidence': '' }"
                >
                  “{{ quote }}”
                </blockquote>
              </div>
            </li>
          </ul>
          <div v-if="extracted.strayFlags.length" class="mt-3 border-t border-border pt-3">
            <h3 class="text-sm text-muted-foreground">Other unsure fields</h3>
            <ul
              class="mt-2 grid gap-x-4 gap-y-2 text-xs @lg/main:grid-cols-[minmax(0,14rem)_minmax(0,1fr)]"
              aria-label="Other unsure fields"
            >
              <li
                v-for="flag in extracted.strayFlags"
                :key="flag.field"
                class="grid justify-items-start gap-1 @lg/main:col-span-2 @lg/main:grid-cols-subgrid @lg/main:items-start"
              >
                <InertPill :variant="InertPillVariant.Warning" is-shrinkable>? {{ flag.field }}</InertPill>
                <span class="min-w-0 break-words">
                  {{ flag.reason }}
                  <template v-if="flag.proposed">→ {{ flag.proposed }}</template>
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
