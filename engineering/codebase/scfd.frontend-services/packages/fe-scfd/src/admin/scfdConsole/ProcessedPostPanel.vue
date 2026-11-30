<script setup lang="ts">
import { computed, onScopeDispose, shallowRef, watch } from 'vue';
import { MapLinks } from '@wow-two-beta/fe/domain/maps';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { EmptyState } from '@wow-two-beta/fe/presentation/display';
import type { SourcePostModel, SourceProcessedPostDetailsModel } from '../../contracts';
import ConsoleLink from './ConsoleLink.vue';
import { eventKindIconOf } from './EventKindIcons';
import CollectionPill from './CollectionPill.vue';
import ProcessedPostHeader from './ProcessedPostHeader.vue';
import ProcessingPasses from './ProcessingPasses.vue';
import { useScfdConsole } from './ScfdConsole';
import {
  certaintyTone,
  entityTypeWords,
  extractionRows,
  tagFlagLabel,
  VerdictWords,
  verdictTone,
} from './ProcessedWords';
import { webUrlOf } from './SourceWords';

/**
 * One post as the AI passes read it, in full: the photo gallery, then the classification with
 * its verdict, reason and confidence; every tag; the extraction with each field's value, how sure the answer is, its
 * quotes from the post and its unsure flags; each processing pass with its final call and earlier attempts; and the
 * links to the captured post and the original. The verdict, the tags and the links sit in a side column beside the
 * post on a wide page and below its header on a narrow one. A section the post has no data for does not show. The
 * card in the Processed tab opens this page.
 */
defineOptions({ name: 'ProcessedPostPanel' });
const props = defineProps<{ sourceId: string; postId: string }>();
const session = useScfdConsole();
const source = computed(() => session.overviewOf(props.sourceId));
const headerSource = computed(() => source.value ?? { sourceId: props.sourceId, family: 'site' as const });
const details = shallowRef<SourceProcessedPostDetailsModel>();
const captured = shallowRef<SourcePostModel>();
const state = shallowRef<'loading' | 'ready' | 'unavailable'>('loading');
let read: AbortController | null = null;

async function load() {
  read?.abort();
  const controller = new AbortController();
  read = controller;
  state.value = 'loading';
  details.value = undefined;
  captured.value = undefined;
  session.pageTitle.value = undefined;
  const { sourceId, postId } = props;
  const [result, posts] = await Promise.all([
    session.readSourceProcessedPost(sourceId, postId, controller.signal),
    session.querySourcePosts(sourceId, { postId, limit: 1 }, controller.signal),
  ]);
  if (controller.signal.aborted) return;
  state.value = result.ok ? 'ready' : 'unavailable';
  if (result.ok) {
    if (posts.ok) captured.value = posts.value.items.find((item) => item.postId === postId);
    details.value = result.value;
    session.pageTitle.value = result.value.post.title;
  }
}
watch(() => [props.sourceId, props.postId], load, { immediate: true });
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
const classification = computed(() => post.value?.classification);
const extraction = computed(() => post.value?.extraction);
const classificationKindIcon = computed(() => {
  const isEvent =
    tags.value?.entityType === 'event' || post.value?.kind === 'event' || extraction.value?.useCase === 'extract-event';
  return isEvent ? eventKindIconOf(classification.value?.kind) : undefined;
});
const formatIcon = computed(() => eventKindIconOf(extraction.value?.event?.format));
const primary = computed(() => tags.value?.domains.find((domain) => domain.primary));
const otherDomains = computed(() => tags.value?.domains.filter((domain) => !domain.primary) ?? []);
const extracted = computed(() =>
  extraction.value ? extractionRows(extraction.value, details.value?.evidence ?? []) : undefined,
);
const extractionLabel = computed(() =>
  extraction.value?.useCase === 'extract-listing' ? 'Listing extraction' : 'Event extraction',
);
const original = computed(() => (post.value?.state === 'gone' ? undefined : webUrlOf(post.value?.url)));

const SectionClass = 'min-w-0 rounded-2xl border border-border bg-card p-5';
const TermClass = 'text-xs text-muted-foreground';
const LinkClass =
  'inline-flex h-9 items-center gap-1.5 rounded-lg border border-border bg-card px-3 text-sm font-medium hover:bg-muted focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring';
</script>

<template>
  <div class="@container flex min-w-0 flex-col gap-5" role="region" aria-label="Processed post">
    <ConsoleLink
      :to="{ kind: 'source', id: props.sourceId, tab: 'processed' }"
      class="inline-flex w-fit items-center gap-1.5 text-sm text-muted-foreground hover:text-foreground"
    >
      <svg
        width="14"
        height="14"
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        stroke-width="2.2"
        aria-hidden="true"
      >
        <path d="M15 6l-6 6 6 6" stroke-linecap="round" stroke-linejoin="round" />
      </svg>
      Processed posts of {{ source?.name ?? 'the source' }}
    </ConsoleLink>

    <p v-if="state === 'loading'" class="text-sm text-muted-foreground" role="status">Reading the processed post…</p>
    <div v-else-if="state === 'unavailable'" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState
        title="Could not read this processed post"
        description="It may not be processed yet, or the console could not reach SCFD."
      >
        <template #actions>
          <Button variant="outline" @click="load">Retry</Button>
          <ConsoleLink
            :to="{ kind: 'source', id: props.sourceId, tab: 'posts', post: props.postId }"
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
        <ProcessedPostHeader :source="headerSource" :post="post" :image-urls="imageUrls" />
      </div>

      <div
        class="grid min-w-0 items-start gap-5 @2xl:grid-cols-2 @5xl:col-start-2 @5xl:row-span-2 @5xl:row-start-1 @5xl:grid-cols-1"
        v-bind="{ 'data-processed-side': '' }"
      >
        <section v-if="classification" aria-label="Classification" :class="SectionClass">
          <h2 class="text-lg font-semibold">Classification</h2>
          <dl class="mt-3 grid gap-3 text-sm">
            <div>
              <dt :class="TermClass">Verdict</dt>
              <dd class="mt-1">
                <CollectionPill :tone="verdictTone(classification.verdict)">
                  {{ VerdictWords[classification.verdict] }}
                </CollectionPill>
              </dd>
            </div>
            <div v-if="classification.reason">
              <dt :class="TermClass">Reason</dt>
              <dd class="mt-0.5 break-words">{{ classification.reason }}</dd>
            </div>
            <div class="flex flex-wrap gap-x-8 gap-y-3">
              <div v-if="typeof classification.confidence === 'number'">
                <dt :class="TermClass">Confidence</dt>
                <dd class="mt-0.5 font-medium">{{ Math.round(classification.confidence * 100) }}%</dd>
              </div>
              <div v-if="classification.kind">
                <dt :class="TermClass">Kind</dt>
                <dd class="mt-0.5 flex items-center gap-1.5 font-medium">
                  <Icon v-if="classificationKindIcon" :icon="classificationKindIcon" :size="13" class="shrink-0" />
                  {{ classification.kind }}
                </dd>
              </div>
            </div>
            <div>
              <dt :class="TermClass">Classifier</dt>
              <dd class="mt-0.5 font-mono text-xs break-all">{{ classification.classifier }}</dd>
            </div>
          </dl>
        </section>

        <section aria-label="Tags" :class="SectionClass">
          <h2 class="text-lg font-semibold">Tags</h2>
          <p v-if="tags.status !== 'done'" class="mt-3 text-sm text-destructive" role="status">
            Tagging {{ tags.status }}
            <template v-if="tags.error">· {{ tags.error }}</template>
          </p>
          <template v-else>
            <dl class="mt-3 grid gap-3 text-sm">
              <div class="flex flex-wrap gap-x-8 gap-y-3">
                <div>
                  <dt :class="TermClass">Entity type</dt>
                  <dd class="mt-1">
                    <CollectionPill tone="info">{{ entityTypeWords(tags.entityType) }}</CollectionPill>
                  </dd>
                </div>
                <div v-if="tags.timeframe">
                  <dt :class="TermClass">Timeframe</dt>
                  <dd class="mt-1">
                    <CollectionPill tone="dashed">{{ tags.timeframe }}</CollectionPill>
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
                  <CollectionPill tone="outline" shrinkable>{{ primary.label }}</CollectionPill>
                  <span class="font-mono text-xs break-all text-muted-foreground">{{ primary.key }}</span>
                </dd>
              </div>
              <div v-if="otherDomains.length">
                <dt :class="TermClass">Other domains</dt>
                <dd class="mt-1">
                  <ul class="flex min-w-0 flex-wrap gap-1.5" aria-label="Other domains">
                    <li v-for="domain in otherDomains" :key="domain.key">
                      <CollectionPill shrinkable v-bind="{ title: domain.key }">{{ domain.label }}</CollectionPill>
                    </li>
                  </ul>
                </dd>
              </div>
              <div v-if="tags.topics.length">
                <dt :class="TermClass">Topics</dt>
                <dd class="mt-1">
                  <ul class="flex min-w-0 flex-wrap gap-1.5" aria-label="Topics">
                    <li v-for="topic in tags.topics" :key="topic">
                      <CollectionPill tone="dashed" shrinkable>#{{ topic }}</CollectionPill>
                    </li>
                  </ul>
                </dd>
              </div>
              <div v-if="tags.about">
                <dt :class="TermClass">About</dt>
                <dd class="mt-0.5 break-words">{{ tags.about }}</dd>
              </div>
            </dl>
            <p v-if="!tags.current" class="mt-3">
              <CollectionPill tone="warning">tags from an earlier text</CollectionPill>
            </p>
            <ul v-if="tags.flags.length" class="mt-3 grid gap-2" aria-label="Unsure tags">
              <li v-for="flag in tags.flags" :key="flag.field" class="grid justify-items-start gap-1 text-xs">
                <CollectionPill tone="warning">? {{ tagFlagLabel(flag.field) }}</CollectionPill>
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
              :to="{ kind: 'source', id: props.sourceId, tab: 'posts', post: props.postId }"
              :class="LinkClass"
            >
              Open post
            </ConsoleLink>
            <a v-if="original" :href="original" target="_blank" rel="noopener noreferrer" :class="LinkClass">
              Open original
              <svg
                width="14"
                height="14"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                stroke-width="2.2"
                stroke-linecap="round"
                stroke-linejoin="round"
                aria-hidden="true"
              >
                <path d="M7 17 17 7M8 7h9v9" />
              </svg>
            </a>
          </div>
        </section>
      </div>

      <div class="@container/main grid min-w-0 gap-5 @5xl:col-start-1">
        <section v-if="extraction && extracted" :aria-label="extractionLabel" :class="SectionClass">
          <div class="flex flex-wrap items-center gap-2">
            <h2 class="text-lg font-semibold">Extraction</h2>
            <CollectionPill v-if="extraction.role" tone="neutral" v-bind="{ 'data-role': '' }">
              {{ extraction.role }}
            </CollectionPill>
            <template v-if="extraction.status !== 'done'">
              <CollectionPill tone="warning" v-bind="{ 'data-status': '' }">{{ extraction.status }}</CollectionPill>
              <span v-if="extraction.error" class="text-sm text-muted-foreground">{{ extraction.error }}</span>
            </template>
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
                  <Icon v-if="row.key === 'format' && formatIcon" :icon="formatIcon" :size="13" class="shrink-0" />
                  <span class="min-w-0 break-words">{{ row.value }}</span>
                  <MapLinks v-if="row.key === 'place' || row.key === 'location'" :query="row.value" />
                  <CollectionPill
                    v-if="row.certainty"
                    :tone="certaintyTone(row.certainty)"
                    v-bind="{ 'data-certainty': '' }"
                  >
                    {{ row.certainty }}
                  </CollectionPill>
                </p>
                <p
                  v-for="flag in row.flags"
                  :key="flag.field"
                  class="flex flex-wrap items-center gap-2 text-xs"
                  v-bind="{ 'data-flag': flag.field }"
                >
                  <CollectionPill tone="warning">? unsure</CollectionPill>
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
                <CollectionPill tone="warning" shrinkable>? {{ flag.field }}</CollectionPill>
                <span class="min-w-0 break-words">
                  {{ flag.reason }}
                  <template v-if="flag.proposed">→ {{ flag.proposed }}</template>
                </span>
              </li>
            </ul>
          </div>
        </section>

        <ProcessingPasses :source-id="props.sourceId" :post-id="props.postId" :passes="details?.passes ?? []" />
      </div>
    </div>
  </div>
</template>
