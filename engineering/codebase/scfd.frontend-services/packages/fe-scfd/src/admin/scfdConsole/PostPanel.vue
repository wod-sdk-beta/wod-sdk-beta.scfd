<script setup lang="ts">
import { computed, shallowRef, watch } from 'vue';
import { Sparkles } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { EmptyState } from '@wow-two-beta/fe/presentation/display';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import ConsoleLink from './ConsoleLink.vue';
import CollectionPill from './CollectionPill.vue';
import ListingOfferPanel from './ListingOfferPanel.vue';
import ListingPostFacts from './ListingPostFacts.vue';
import { listingOf, placeOfListing } from './ListingWords';
import PhotoGallery from './PhotoGallery.vue';
import PostAgePill from './PostAgePill.vue';
import PostPills from './PostPills.vue';
import { useScfdConsole, type PostDetails } from './ScfdConsole';
import type { SourcePostModel } from '../../contracts';
import {
  ageOf,
  changedWords,
  dateTimeOf,
  imageSrcOf,
  sourcePostPlace,
  updatedAtOf,
  webUrlOf,
  whenOf,
} from './SourceWords';

/**
 * The captured post, with shared provenance and the evidence sections selected by its source registry. On a wide page
 * the photos and the listing's facts fill the main column and the offer, place, capture and revisions sit beside them;
 * the processing answers live on the processed post, which the header links when it exists.
 */
defineOptions({ name: 'PostPanel' });
const props = defineProps<{ sourceId: string; postId: string }>();
const session = useScfdConsole();
const source = computed(() => session.overviewOf(props.sourceId));
const view = computed(() => session.capabilities.value[props.sourceId]?.configuration.postView);
const details = shallowRef<PostDetails>();
/** The post as its source's list shows it: the section, the stated start and end, and the link. */
const listed = shallowRef<SourcePostModel>();
const state = shallowRef<'loading' | 'ready' | 'unavailable'>('loading');
/** Whether SCFD holds a processed answer for this post, so the header can link its processed page. */
const isProcessed = shallowRef(false);
let read: AbortController | null = null;

watch(
  () => props.postId,
  async (postId) => {
    read?.abort();
    const controller = new AbortController();
    read = controller;
    state.value = 'loading';
    details.value = undefined;
    listed.value = undefined;
    isProcessed.value = false;
    const [result, list, processed] = await Promise.all([
      session.readPost(postId, controller.signal),
      session.querySourcePosts(props.sourceId, { postId, limit: 1 }, controller.signal),
      session.canReadProcessed.value
        ? session.readSourceProcessedPost(props.sourceId, postId, controller.signal)
        : undefined,
    ]);
    if (controller.signal.aborted) return;
    state.value = result.ok ? 'ready' : 'unavailable';
    if (result.ok) details.value = result.value;
    if (list.ok) listed.value = list.value.items[0];
    isProcessed.value = !!processed?.ok;
  },
  { immediate: true },
);

const post = computed(() => details.value?.post);
const base = computed(() => post.value?.base);
/** The listing facts parsed from the post (rooms, m², floor, price), present on listing posts only. */
const listing = computed(() => listingOf(base.value?.extras?.listing));
const listingPlace = computed(() => {
  const location = listing.value?.place;
  if (!location) return [];
  return [...new Set([placeOfListing(location), location.address].filter((line): line is string => !!line))];
});
const place = computed(() => {
  if (listingPlace.value.length) return listingPlace.value;
  const venue = sourcePostPlace(listed.value?.venue, listed.value?.city);
  return venue && !listed.value?.listing ? [venue] : [];
});
const sourceLink = computed(() => {
  const links = post.value?.links.filter((link) => link.sourceId === props.sourceId) ?? [];
  return links.find((link) => link.role === 'primary') ?? links[0];
});
const gone = computed(() => (sourceLink.value?.state ?? listed.value?.state ?? post.value?.state) === 'gone');
const original = computed(() => webUrlOf(sourceLink.value?.url ?? listed.value?.url));
/** Why the original cannot be opened, when it cannot. */
const unavailable = computed(() => (gone.value ? 'Removed from the source' : 'No link to the original'));
const timestamps = computed(() => {
  const link = sourceLink.value;
  return [
    { label: 'Published', value: listed.value?.postedAt ?? base.value?.postedAt?.value },
    { label: 'First seen', value: listed.value?.firstSeenAt ?? post.value?.firstSeenAtUtc },
    { label: 'Last captured', value: link?.capturedAtUtc },
    { label: 'Last checked', value: link?.lastCheckedAtUtc },
  ].filter((timestamp): timestamp is { label: string; value: string } => !!timestamp.value);
});
/** When SCFD last updated its stored copy, shown beside the first-seen date when it came over a minute later. */
const updatedAt = computed(() =>
  updatedAtOf(
    listed.value?.firstSeenAt ?? post.value?.firstSeenAtUtc,
    listed.value?.lastChangedAt ?? post.value?.lastChangedAtUtc,
  ),
);
/** The source's image list prefers private copies, including when the post's captured URL is older. */
const images = computed(() => {
  const originals = (base.value?.media ?? []).filter((item) => item.kind === 'image').map((item) => item.url);
  const stored = listed.value?.imageUrls ?? [];
  const urls = originals.length
    ? originals.map((url, index) => {
        const copy = stored[index];
        return copy?.startsWith(`/api/sources/${props.sourceId}/assets/`) ? copy : url;
      })
    : stored;
  return urls.map(imageSrcOf).filter((url): url is string => !!url);
});
const kind = computed(() => base.value?.kind ?? 'post');
const hasGallery = computed(() => view.value?.showPhotos !== false && images.value.length > 0);
const capturedText = computed(() => (view.value?.showSourceText ? base.value?.text : undefined));
/** Whether the main column has anything; without it the side panels take the whole width. */
const hasMain = computed(() => hasGallery.value || !!listing.value || !!capturedText.value);
const flags = computed(() => listed.value?.captureFlags ?? []);
const photoIssue = computed(() => {
  if (flags.value.includes('source_warning:photos_not_extracted')) return 'Photos missing from capture';
  if (flags.value.includes('source_warning:photos_incomplete')) return 'Gallery incomplete';
  return undefined;
});
const photoCopyFailed = computed(() => flags.value.includes('photo_copy_failed'));
const phoneNeedsReveal = computed(() => flags.value.includes('source_warning:phone_reveal_required'));
</script>

<template>
  <div class="@container flex min-w-0 flex-col gap-5" role="region" aria-label="Post">
    <ConsoleLink
      :to="{ kind: 'source', id: props.sourceId, tab: 'posts' }"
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
      Posts of {{ source?.name ?? 'the source' }}
    </ConsoleLink>

    <p v-if="state === 'loading'" class="text-sm text-muted-foreground" role="status">Reading the post…</p>
    <div v-else-if="state === 'unavailable'" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState title="Could not read this post" description="It may be gone, or the console could not reach SCFD." />
    </div>
    <template v-else>
      <header class="flex flex-wrap items-start justify-between gap-4">
        <!-- The title column needs 16rem: on a narrower row the actions drop below it, never beside it. -->
        <div class="flex min-w-0 grow basis-64 flex-col gap-3">
          <h1 class="text-2xl font-semibold tracking-tight wrap-anywhere">{{ base?.title ?? 'Untitled post' }}</h1>
          <PostPills
            :kind="kind"
            :pipeline-id="listed?.pipelineId"
            :language="listed?.language"
            :source-name="source?.name"
            :family="source?.family"
            :removed="gone"
            wrap
          />
        </div>
        <div class="flex flex-wrap items-center gap-2">
          <Button v-if="isProcessed" as-child variant="outline">
            <ConsoleLink
              :to="{ kind: 'source', id: props.sourceId, processed: props.postId }"
              v-bind="{ 'data-processed-link': '' }"
            >
              <Icon :icon="Sparkles" :size="14" />
              Open the processed post
            </ConsoleLink>
          </Button>
          <Button v-if="original && !gone" as-child variant="outline">
            <a :href="original" target="_blank" rel="noopener noreferrer">
              Open the original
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
          </Button>
          <Button v-else variant="outline" is-unavailable :unavailable-label="unavailable">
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
              <path d="M7 17 17 7M8 7h9v9M4 4l16 16" />
            </svg>
            {{ unavailable }}
          </Button>
        </div>
      </header>
      <p v-if="gone" class="rounded-xl border border-dashed border-border p-3 text-sm text-muted-foreground">
        Removed from the source: its last check found no live link. SCFD keeps the post as it was collected.
      </p>

      <!--
        Wide: the main column (photos, then the facts) beside a 22rem side column that spans both rows; the second row
        takes the side column's extra height, so the facts follow the photos directly. Narrow: one column, photos first.
      -->
      <div
        class="grid min-w-0 items-start gap-5"
        :class="hasMain && '@5xl:grid-cols-[minmax(0,1fr)_22rem] @5xl:grid-rows-[auto_1fr]'"
      >
        <PhotoGallery v-if="hasGallery" :images="images" :is-muted="gone" class="@5xl:col-start-1" />
        <aside
          aria-label="Post summary"
          class="grid min-w-0 items-start gap-5 @2xl:grid-cols-2"
          :class="hasMain ? '@5xl:col-start-2 @5xl:row-span-2 @5xl:row-start-1 @5xl:grid-cols-1' : '@5xl:grid-cols-3'"
        >
          <ListingOfferPanel v-if="listing" :listing="listing" />
          <section v-if="place.length" aria-label="Place" class="min-w-0 rounded-2xl border border-border bg-card p-5">
            <h2 class="text-lg font-semibold">Place</h2>
            <p v-for="line in place" :key="line" class="mt-2 break-words text-sm text-muted-foreground">{{ line }}</p>
          </section>
          <section
            v-if="sourceLink?.externalKey || timestamps.length || flags.length"
            aria-label="Capture"
            class="min-w-0 rounded-2xl border border-border bg-card p-5"
          >
            <h2 class="text-lg font-semibold">Capture</h2>
            <dl v-if="sourceLink?.externalKey" class="mt-3 grid grid-cols-[auto_minmax(0,1fr)] gap-x-4 text-sm">
              <dt class="text-muted-foreground">Original post ID</dt>
              <dd class="break-words font-semibold">{{ sourceLink.externalKey }}</dd>
            </dl>
            <div v-if="timestamps.length" class="mt-3 flex flex-wrap gap-2">
              <template v-for="timestamp in timestamps" :key="timestamp.label">
                <Tooltip :content="dateTimeOf(timestamp.value)" :open-delay="200">
                  <CollectionPill
                    tone="outline"
                    size="md"
                    v-bind="{ tabindex: 0 }"
                    class="focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
                  >
                    <span class="text-muted-foreground">{{ timestamp.label }}</span>
                    <time :datetime="timestamp.value">{{ ageOf(timestamp.value, undefined, true) }}</time>
                  </CollectionPill>
                </Tooltip>
                <PostAgePill
                  v-if="timestamp.label === 'First seen' && updatedAt"
                  :at="updatedAt"
                  kind="updated"
                  tone="outline"
                />
              </template>
            </div>
            <div v-if="flags.length" class="mt-3 flex flex-wrap items-center gap-2" aria-label="Capture issues">
              <CollectionPill v-if="photoIssue" tone="warning">{{ photoIssue }}</CollectionPill>
              <CollectionPill v-if="photoCopyFailed" tone="warning">photo copy failed</CollectionPill>
              <CollectionPill v-if="phoneNeedsReveal" tone="warning">phone needs manual reveal</CollectionPill>
              <a
                v-if="phoneNeedsReveal && original && !gone"
                :href="original"
                target="_blank"
                rel="noopener noreferrer"
                class="rounded-sm text-sm font-medium text-primary underline-offset-4 hover:underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring"
              >
                View phone on OLX
              </a>
            </div>
          </section>
          <section aria-label="Revisions" class="min-w-0 rounded-2xl border border-border bg-card p-5">
            <h2 class="text-lg font-semibold">Revisions</h2>
            <ul v-if="details?.revisions.length" class="mt-2 divide-y divide-border">
              <li v-for="revision in details.revisions" :key="revision.revision" class="py-2.5 text-sm">
                <div class="flex flex-wrap items-baseline justify-between gap-x-3">
                  <span class="font-semibold">Revision {{ revision.revision }}</span>
                  <span class="text-muted-foreground tabular-nums">{{ whenOf(revision.at) }}</span>
                </div>
                <p class="mt-0.5 break-words">{{ changedWords(revision.changed) }}</p>
              </li>
            </ul>
            <p v-else class="mt-3 text-sm text-muted-foreground">
              Revision {{ post?.revision }} · collected before revisions were kept.
            </p>
          </section>
        </aside>
        <div v-if="listing || capturedText" class="@container/main min-w-0 @5xl:col-start-1">
          <div class="grid gap-5 @2xl/main:grid-cols-2">
            <ListingPostFacts v-if="listing" :listing="listing" />
            <section
              v-if="capturedText"
              aria-label="Captured text"
              class="col-span-full min-w-0 rounded-2xl border border-border bg-card p-5"
            >
              <h2 class="text-lg font-semibold">Captured text</h2>
              <p class="mt-3 max-w-prose whitespace-pre-wrap break-words text-base">{{ capturedText }}</p>
            </section>
          </div>
        </div>
      </div>
    </template>
  </div>
</template>
