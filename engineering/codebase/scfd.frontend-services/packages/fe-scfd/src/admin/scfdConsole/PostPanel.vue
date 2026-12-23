<script setup lang="ts">
import { computed, onScopeDispose, shallowRef, watch } from 'vue';
import { ArrowUpRight, Sparkles, Unlink } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { Button, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { EmptyState, InertPillVariant, InertPill } from '@wod-sdk-beta/fe/presentation/display';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import BackLink from './BackLink.vue';
import ConsoleLink from './ConsoleLink.vue';
import ListingOfferPanel from './ListingOfferPanel.vue';
import ListingPostFacts from './ListingPostFacts.vue';
import { listingOf, placeOfListing, textOf } from './ListingWords';

import PhotoGallery from './PhotoGallery.vue';
import PostAgePill from './PostAgePill.vue';
import PostPills from './PostPills.vue';
import { useScfdConsole, type PostDetails } from './ScfdConsole';

import { type ContentSourcePostModel, CaptureFlag, PostStatus, LinkRoleType, MediaType } from '../../contracts';

import {
  ageOf,
  agoOf,
  updatedWords,
  dateTimeOf,
  imageSrcOf,
  contentSourcePostPlace,
  updatedAtOf,
  webUrlOf,
  whenOf,
} from './ContentSourceWords';
import { HttpStatus } from './HttpStatus';
import ReadFailure from './ReadFailure.vue';
import { ReadState } from './ReadState';

import { Size, FocusRing } from '@wod-sdk-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';

import { ContentSourceTab } from './ContentSourceTab';

import { PostDateKind } from './PostDateKind';

import { PostTimestampKey } from './PostTimestampKey';

/** The captured post, with shared provenance and the evidence sections its source registry selects. */
defineOptions({ name: 'PostPanel' });
const props = defineProps<{ contentSourceId: string; postId: string }>();
const session = useScfdConsole();
const source = computed(() => session.overviewOf(props.contentSourceId));
const view = computed(() => session.capabilities.value[props.contentSourceId]?.configuration.postView);
const details = shallowRef<PostDetails>();
/** Whether the source's own row or processed answer of the post could not be read, so some facts are missing. */
const detailsFailed = shallowRef(false);
/** The post as its source's list shows it: the section, the stated start and end, and the link. */
const listed = shallowRef<ContentSourcePostModel>();
const state = shallowRef<ReadState>(ReadState.Loading);
/** Whether SCFD holds a processed answer for this post, so the header can link its processed page. */
const isProcessed = shallowRef(false);
let read: AbortController | null = null;

async function load() {
  read?.abort();
  const controller = new AbortController();
  read = controller;
  state.value = ReadState.Loading;
  details.value = undefined;
  detailsFailed.value = false;
  listed.value = undefined;
  isProcessed.value = false;
  session.pageTitle.value = undefined;
  const { contentSourceId, postId } = props;
  const [result, list, processed] = await Promise.all([
    session.readPost(postId, controller.signal),
    session.queryContentSourcePosts(contentSourceId, { postId, limit: 1 }, controller.signal),
    session.canReadProcessed.value
      ? session.readContentSourceProcessedPost(contentSourceId, postId, controller.signal)
      : undefined,
  ]);
  if (controller.signal.aborted) return;
  if (!result.ok) {
    state.value = result.failure.status === HttpStatus.NotFound ? ReadState.Missing : ReadState.Unavailable;
    return;
  }
  state.value = ReadState.Ready;
  details.value = result.value;
  session.pageTitle.value = result.value.post.base.title;
  if (list.ok) listed.value = list.value.items[0];
  isProcessed.value = !!processed?.ok;
  // A post the passes have not read yet answers 404, which is an answer and not a failure.
  detailsFailed.value =
    !list.ok || (processed !== undefined && !processed.ok && processed.failure.status !== HttpStatus.NotFound);
}
watch(() => [props.contentSourceId, props.postId], load, { immediate: true });
onScopeDispose(() => {
  read?.abort();
  session.pageTitle.value = undefined;
});

const post = computed(() => details.value?.post);
const base = computed(() => post.value?.base);
/** The listing facts parsed from the post (rooms, m², floor, price), present on listing posts only. */
const listing = computed(() => listingOf(base.value?.extras?.listing));
const listingPlace = computed(() => {
  const location = listing.value?.place;
  if (!location) return [];
  return [...new Set([placeOfListing(location), textOf(location.address)].filter((line): line is string => !!line))];
});
const place = computed(() => {
  if (listingPlace.value.length) return listingPlace.value;
  const venue = contentSourcePostPlace(listed.value?.venue, listed.value?.city);
  return venue && !listed.value?.listing ? [venue] : [];
});
const contentSourceLink = computed(() => {
  const links = post.value?.links.filter((link) => link.contentSourceId === props.contentSourceId) ?? [];
  return links.find((link) => link.roleType === LinkRoleType.Primary) ?? links[0];
});
const gone = computed(
  () => (contentSourceLink.value?.status ?? listed.value?.status ?? post.value?.status) === PostStatus.Gone,
);
const original = computed(() => webUrlOf(contentSourceLink.value?.url ?? listed.value?.url));
/** Why the original cannot be opened, when it cannot. */
const unavailable = computed(() => (gone.value ? 'Removed from the source' : 'No link to the original'));
const timestamps = computed(() => {
  const link = contentSourceLink.value;
  return [
    {
      key: PostTimestampKey.Published,
      label: 'Published',
      value: listed.value?.postedAt ?? base.value?.postedAt?.value,
    },
    {
      key: PostTimestampKey.FirstSeen,
      label: 'First seen',
      value: listed.value?.firstSeenAt ?? post.value?.firstSeenAtUtc,
    },
    { key: PostTimestampKey.LastCaptured, label: 'Last captured', value: link?.capturedAtUtc },
    { key: PostTimestampKey.LastChecked, label: 'Last checked', value: link?.lastCheckedAtUtc },
    { key: PostTimestampKey.Removed, label: 'Removed', value: listed.value?.goneAt },
  ].filter((timestamp): timestamp is { key: PostTimestampKey; label: string; value: string } => !!timestamp.value);
});
/** When SCFD last updated its stored copy, shown beside the first-seen date when it came over a minute later. */
const updatedAt = computed(() =>
  updatedAtOf(
    listed.value?.firstSeenAt ?? post.value?.firstSeenAtUtc,
    listed.value?.lastUpdatedAt ?? post.value?.lastUpdatedAtUtc,
  ),
);
/** The source's image list prefers private copies, including when the post's captured URL is older. */
const images = computed(() => {
  const originals = (base.value?.media ?? []).filter((item) => item.type === MediaType.Image).map((item) => item.url);
  const stored = listed.value?.imageUrls ?? [];
  const urls = originals.length
    ? originals.map((url, index) => {
        const copy = stored[index];
        return copy?.startsWith(`/api/content-sources/${props.contentSourceId}/assets/`) ? copy : url;
      })
    : stored;
  return urls.map(imageSrcOf).filter((url): url is string => !!url);
});
const kind = computed(() => base.value?.type ?? 'post');
const hasGallery = computed(() => view.value?.shouldShowPhotos !== false && images.value.length > 0);
const capturedText = computed(() => (view.value?.shouldShowSourceText ? base.value?.text : undefined));
/** Whether the main column has anything; without it the side panels take the whole width. */
const hasMain = computed(() => hasGallery.value || !!listing.value || !!capturedText.value);
const flags = computed(() => listed.value?.captureFlags ?? []);
const photoIssue = computed(() => {
  if (flags.value.includes(CaptureFlag.PhotosNotExtracted)) return 'Photos missing from capture';
  if (flags.value.includes(CaptureFlag.PhotosIncomplete)) return 'Gallery incomplete';
  return undefined;
});
const photoCopyFailed = computed(() => flags.value.includes(CaptureFlag.PhotoCopyFailed));
const phoneNeedsReveal = computed(() => flags.value.includes(CaptureFlag.PhoneRevealRequired));
</script>

<template>
  <div class="@container flex min-w-0 flex-col gap-5" role="region" aria-label="Post">
    <BackLink
      :to="{ kind: PlaceKind.Source, id: props.contentSourceId, tab: ContentSourceTab.Posts }"
      :label="`Posts of ${source?.name ?? 'the source'}`"
    />

    <p v-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">Reading the post…</p>
    <ReadFailure v-else-if="state === ReadState.Unavailable" what="This post" :state="state" :retry="load" />
    <div v-else-if="state === ReadState.Missing" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState title="Post not found" description="This post is not among the posts you can see." />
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
            :platform-instance-type="source?.platformInstanceType"
            :removed="gone"
            wrap
          />
        </div>
        <div class="flex flex-wrap items-center gap-2">
          <Button v-if="isProcessed" as-child :variant="ButtonVariant.Outline">
            <ConsoleLink
              :to="{ kind: PlaceKind.Source, id: props.contentSourceId, processed: props.postId }"
              v-bind="{ 'data-processed-link': '' }"
            >
              <Icon :icon="Sparkles" :size="14" />
              Open the processed post
            </ConsoleLink>
          </Button>
          <Button v-if="original && !gone" as-child :variant="ButtonVariant.Outline">
            <a :href="original" target="_blank" rel="noopener noreferrer">
              Open the original
              <Icon :icon="ArrowUpRight" :size="14" />
            </a>
          </Button>
          <Button v-else :variant="ButtonVariant.Outline" is-unavailable :unavailable-label="unavailable">
            <Icon :icon="Unlink" :size="14" />
            {{ unavailable }}
          </Button>
        </div>
      </header>
      <ReadFailure v-if="detailsFailed" what="Some of this post’s facts" :state="ReadState.Unavailable" :retry="load" />
      <p v-if="gone" class="rounded-xl border border-dashed border-border p-3 text-sm text-muted-foreground">
        Removed from the source{{ listed?.goneAt ? ` ${agoOf(listed.goneAt)}` : '' }}: its last check found no live
        link. SCFD keeps the post as it was collected.
      </p>

      <!-- Wide: the main column beside a 22rem side column spanning both rows. Narrow: one column, photos first. -->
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
            v-if="contentSourceLink?.externalKey || timestamps.length || flags.length"
            aria-label="Capture"
            class="min-w-0 rounded-2xl border border-border bg-card p-5"
          >
            <h2 class="text-lg font-semibold">Capture</h2>
            <dl v-if="contentSourceLink?.externalKey" class="mt-3 grid grid-cols-[auto_minmax(0,1fr)] gap-x-4 text-sm">
              <dt class="text-muted-foreground">Original post ID</dt>
              <dd class="break-words font-semibold">{{ contentSourceLink.externalKey }}</dd>
            </dl>
            <div v-if="timestamps.length" class="mt-3 flex flex-wrap gap-2">
              <template v-for="timestamp in timestamps" :key="timestamp.key">
                <Tooltip :content="dateTimeOf(timestamp.value)" :open-delay="200">
                  <InertPill
                    :variant="InertPillVariant.Outline"
                    :size="Size.Lg"
                    v-bind="{ tabindex: 0 }"
                    :class="FocusRing.Default"
                  >
                    <span class="text-muted-foreground">{{ timestamp.label }}</span>
                    <time :datetime="timestamp.value">{{ ageOf(timestamp.value, undefined, true) }}</time>
                  </InertPill>
                </Tooltip>
                <PostAgePill
                  v-if="timestamp.key === PostTimestampKey.FirstSeen && updatedAt"
                  :at="updatedAt"
                  :kind="PostDateKind.Updated"
                  :variant="InertPillVariant.Outline"
                />
              </template>
            </div>
            <div v-if="flags.length" class="mt-3 flex flex-wrap items-center gap-2" aria-label="Capture issues">
              <InertPill v-if="photoIssue" :variant="InertPillVariant.Warning">{{ photoIssue }}</InertPill>
              <InertPill v-if="photoCopyFailed" :variant="InertPillVariant.Warning">photo copy failed</InertPill>
              <InertPill v-if="phoneNeedsReveal" :variant="InertPillVariant.Warning">
                phone needs manual reveal
              </InertPill>
              <a
                v-if="phoneNeedsReveal && original && !gone"
                :href="original"
                target="_blank"
                rel="noopener noreferrer"
                class="rounded-sm text-sm font-medium text-primary underline-offset-4 hover:underline"
                :class="FocusRing.Default"
              >
                View phone on OLX
              </a>
            </div>
          </section>
          <section aria-label="Revisions" class="min-w-0 rounded-2xl border border-border bg-card p-5">
            <h2 class="text-lg font-semibold">Revisions</h2>
            <ReadFailure
              v-if="!details?.revisions"
              what="The revisions"
              :state="ReadState.Unavailable"
              :retry="load"
              class="mt-3"
            />
            <ul v-else-if="details.revisions.length" class="mt-2 divide-y divide-border">
              <li v-for="revision in details.revisions" :key="revision.revision" class="py-2.5 text-sm">
                <div class="flex flex-wrap items-baseline justify-between gap-x-3">
                  <span class="font-semibold">Revision {{ revision.revision }}</span>
                  <span class="text-muted-foreground tabular-nums">{{ whenOf(revision.at) }}</span>
                </div>
                <p class="mt-0.5 break-words">{{ updatedWords(revision.updatedFields) }}</p>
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
