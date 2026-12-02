<script setup lang="ts">
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue';
import { Button, ButtonVariant } from '@wow-two-beta/fe/presentation/actions';
import { Card, EmptyState } from '@wow-two-beta/fe/presentation/display';
import { type EntityPostModel, type EntityTimelineModel, Certainty, EntityStatus } from '../../contracts';
import BackLink from './BackLink.vue';
import ConsoleLink from './ConsoleLink.vue';
import CollectionPill from './CollectionPill.vue';
import PillIcon from './PillIcon.vue';
import { kindGlyphOf } from './PostGlyphs';
import {
  cadenceWords,
  domainWords,
  entityKindWords,
  occurrenceDates,
  occurrenceStatusWords,
  occurrenceTone,
  postsByYear,
  roleTone,
  roleWords,
} from './EntityWords';
import { placeText } from './ProcessedWords';
import { dateOf, PillTone } from './SourceWords';
import { useScfdConsole } from './ScfdConsole';
import { ReadState } from './ReadState';
import { Padding, Size } from '@wow-two-beta/fe/foundation/styles';
import { PlaceKind } from './PlaceKind';
import { HttpStatus } from './HttpStatus';
import { SourceTab } from './SourceTab';

/**
 * One entity: its name above the page, then on a wide page the years it ran in a main column, newest first — the
 * occurrences that year with their dates, status and place, and the posts about that year from every source with their
 * roles, each linking to its post page — beside a 22rem side column with its cadence, predicted next run, post counts,
 * dates seen and other names. On a narrow page the facts come first, then the years. It names what failed to load and
 * offers a retry.
 */
defineOptions({ name: 'EntityPanel' });
const props = defineProps<{ entityId: string }>();
const session = useScfdConsole();

const PostsPage = 200;
const entity = shallowRef<EntityTimelineModel>();
const posts = shallowRef<readonly EntityPostModel[]>([]);
const next = ref<string>();
const state = ref<ReadState>(ReadState.Loading);
const postsFailed = ref(false);
const retrying = ref(false);
const appending = ref(false);
const moreFailed = ref(false);
let read: AbortController | undefined;

/** The entity's own name; the generic word only when the model carries none. */
const title = computed(() => entity.value?.name.trim() || 'Entity');
const predicted = computed(() =>
  entity.value?.years.flatMap((year) => year.occurrences).find((occurrence) => occurrence.predicted),
);
const byYear = computed(() => postsByYear(posts.value));
const years = computed(() => {
  const value = entity.value;
  if (!value) return [];
  const known = new Map(value.years.map((year) => [year.year, year]));
  const all = [...new Set([...known.keys(), ...byYear.value.keys()])].sort((a, b) => b - a);
  return all.map((year) => ({
    year,
    occurrences: known.get(year)?.occurrences ?? [],
    count: known.get(year)?.posts ?? 0,
    posts: byYear.value.get(year) ?? [],
  }));
});

async function load() {
  read?.abort();
  const controller = new AbortController();
  read = controller;
  state.value = ReadState.Loading;
  postsFailed.value = false;
  moreFailed.value = false;
  entity.value = undefined;
  posts.value = [];
  next.value = undefined;
  session.pageTitle.value = undefined;
  const [timeline, page] = await Promise.all([
    session.readEntity(props.entityId, controller.signal),
    session.readEntityPosts(props.entityId, { limit: PostsPage }, controller.signal),
  ]);
  if (controller.signal.aborted) return;
  if (!timeline.ok) {
    state.value = timeline.failure.status === HttpStatus.NotFound ? ReadState.Missing : ReadState.Unavailable;
    return;
  }
  entity.value = timeline.value;
  session.pageTitle.value = timeline.value.name.trim() || undefined;
  if (page.ok) {
    posts.value = page.value.data;
    next.value = page.value.hasMore ? page.value.next : undefined;
  } else postsFailed.value = true;
  state.value = ReadState.Ready;
}

/** Reads the first page of posts again after it failed; the entity itself is already shown. */
async function retryPosts() {
  const controller = read;
  if (!controller || retrying.value) return;
  retrying.value = true;
  const page = await session.readEntityPosts(props.entityId, { limit: PostsPage }, controller.signal);
  retrying.value = false;
  if (controller.signal.aborted || !page.ok) return;
  postsFailed.value = false;
  posts.value = page.value.data;
  next.value = page.value.hasMore ? page.value.next : undefined;
}

async function more() {
  if (!next.value || appending.value) return;
  const controller = read ?? new AbortController();
  appending.value = true;
  moreFailed.value = false;
  const page = await session.readEntityPosts(
    props.entityId,
    { limit: PostsPage, cursor: next.value },
    controller.signal,
  );
  appending.value = false;
  if (controller.signal.aborted) return;
  if (!page.ok) {
    moreFailed.value = true;
    return;
  }
  posts.value = [...posts.value, ...page.value.data];
  next.value = page.value.hasMore ? page.value.next : undefined;
}

watch([() => props.entityId, session.containerId], load, { immediate: true });
onScopeDispose(() => {
  read?.abort();
  session.pageTitle.value = undefined;
});

function postPlace(post: EntityPostModel) {
  return post.sourceId
    ? ({ kind: PlaceKind.Source, id: post.sourceId, tab: SourceTab.Posts, post: post.postId } as const)
    : undefined;
}
</script>

<template>
  <div v-if="entity" class="@container flex min-w-0 flex-col gap-5">
    <BackLink :to="{ kind: PlaceKind.Entities }" label="All entities" />

    <header class="flex min-w-0 flex-wrap items-center gap-2">
      <h1 class="min-w-0 text-2xl font-semibold tracking-tight wrap-anywhere">{{ title }}</h1>
      <CollectionPill :tone="PillTone.Info">
        <template #icon><PillIcon :name="kindGlyphOf(entity.entityType)" /></template>
        {{ entityKindWords(entity.entityType) }}
      </CollectionPill>
      <CollectionPill v-if="entity.primaryDomain" :tone="PillTone.Outline" v-bind="{ title: entity.primaryDomain }">
        {{ domainWords(entity.primaryDomain) }}
      </CollectionPill>
      <CollectionPill v-if="entity.status !== EntityStatus.Active" :tone="PillTone.Warning">
        {{ entity.status }}
      </CollectionPill>
    </header>
    <p v-if="entity.requestedId" class="text-sm text-muted-foreground" role="status">
      The entity asked for was merged into this one.
    </p>

    <!--
      Wide: the years in the main column beside a 22rem side column of facts. Narrow: one column, the facts first.
    -->
    <div class="grid min-w-0 items-start gap-5 @5xl:grid-cols-[minmax(0,1fr)_22rem]">
      <aside aria-label="Entity facts" class="min-w-0 @5xl:col-start-2 @5xl:row-start-1">
        <Card :padding="Padding.Xl" class="min-w-0">
          <h2 class="text-lg font-semibold">Facts</h2>
          <dl class="mt-3 grid grid-cols-[repeat(auto-fit,minmax(10rem,1fr))] gap-3 text-sm">
            <div>
              <dt class="text-muted-foreground">Cadence</dt>
              <dd class="font-semibold">
                {{ cadenceWords(entity.cadence) }}
                <span v-if="entity.cadenceConfidence" class="font-normal text-muted-foreground">
                  · {{ Math.round(entity.cadenceConfidence * 100) }}% sure
                </span>
              </dd>
            </div>
            <div>
              <dt class="text-muted-foreground">Next run</dt>
              <dd class="font-semibold">{{ predicted ? `${occurrenceDates(predicted)} · predicted` : '—' }}</dd>
            </div>
            <div>
              <dt class="text-muted-foreground">Posts</dt>
              <dd class="font-semibold">
                {{ entity.posts }} from {{ entity.sources }} {{ entity.sources === 1 ? 'source' : 'sources' }}
              </dd>
            </div>
            <div>
              <dt class="text-muted-foreground">Seen</dt>
              <dd class="font-semibold">{{ dateOf(entity.firstSeenAtUtc) }} – {{ dateOf(entity.lastSeenAtUtc) }}</dd>
            </div>
            <div v-if="entity.aliases.length" class="col-span-full">
              <dt class="text-muted-foreground">Also known as</dt>
              <dd class="break-words">{{ entity.aliases.join(' · ') }}</dd>
            </div>
          </dl>
        </Card>
      </aside>

      <div class="@container/main min-w-0 @5xl:col-start-1 @5xl:row-start-1">
        <div class="grid items-start gap-5 @2xl/main:grid-cols-2">
          <div
            v-if="postsFailed"
            class="col-span-full flex flex-wrap items-center gap-3 text-sm text-muted-foreground"
            v-bind="{ 'data-posts-failed': '' }"
          >
            <span role="status">Could not load this entity's posts.</span>
            <Button :variant="ButtonVariant.Outline" :size="Size.Sm" :is-disabled="retrying" @click="retryPosts">
              Retry
            </Button>
          </div>
          <section v-for="row in years" :key="row.year" class="min-w-0" :aria-label="String(row.year)">
            <Card :padding="Padding.Xl" class="grid gap-3">
              <h2 class="flex items-baseline gap-2 text-lg font-semibold">
                {{ row.year }}
                <span class="text-xs font-normal text-muted-foreground">
                  {{ row.count }} {{ row.count === 1 ? 'post' : 'posts' }}
                </span>
              </h2>
              <ul v-if="row.occurrences.length" class="grid gap-1.5" aria-label="Occurrences">
                <li
                  v-for="occurrence in row.occurrences"
                  :key="occurrence.id"
                  class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-sm"
                >
                  <span class="font-semibold">{{ occurrence.label }}</span>
                  <span class="tabular-nums">{{ occurrenceDates(occurrence) }}</span>
                  <CollectionPill :tone="occurrenceTone(occurrence)">
                    {{ occurrenceStatusWords(occurrence) }}
                  </CollectionPill>
                  <span
                    v-if="occurrence.certainty === Certainty.Estimated && !occurrence.predicted"
                    class="text-muted-foreground"
                  >
                    estimated
                  </span>
                  <span v-if="occurrence.place" class="text-muted-foreground">
                    {{ placeText(occurrence.place.venue, occurrence.place.city, occurrence.place.country) }}
                  </span>
                </li>
              </ul>
              <ul v-if="row.posts.length" class="grid gap-1 border-t border-border pt-3" aria-label="Posts">
                <li
                  v-for="post in row.posts"
                  :key="post.postId"
                  class="flex min-w-0 flex-wrap items-center gap-x-2 gap-y-1 text-sm"
                >
                  <CollectionPill :tone="roleTone(post.role)">{{ roleWords(post) }}</CollectionPill>
                  <ConsoleLink
                    v-if="postPlace(post)"
                    :to="postPlace(post)!"
                    class="min-w-0 font-medium break-words hover:underline"
                  >
                    {{ post.title ?? 'Untitled post' }}
                  </ConsoleLink>
                  <span v-else class="min-w-0 font-medium break-words">{{ post.title ?? 'Untitled post' }}</span>
                  <span class="text-muted-foreground">
                    {{ post.source ?? 'Unknown source' }}
                    <template v-if="post.postedAt">· {{ dateOf(post.postedAt) }}</template>
                  </span>
                </li>
              </ul>
              <p v-else-if="!row.occurrences.length" class="text-sm text-muted-foreground">
                Nothing recorded this year.
              </p>
            </Card>
          </section>
          <div v-if="next" class="col-span-full flex flex-wrap items-center gap-3">
            <template v-if="moreFailed">
              <span class="text-sm text-muted-foreground" role="status" v-bind="{ 'data-more-failed': '' }">
                Could not load more posts.
              </span>
              <Button :variant="ButtonVariant.Outline" :is-disabled="appending" @click="more">
                {{ appending ? 'Loading…' : 'Retry' }}
              </Button>
            </template>
            <Button v-else :variant="ButtonVariant.Outline" :is-disabled="appending" @click="more">
              {{ appending ? 'Loading…' : 'Show more posts' }}
            </Button>
          </div>
        </div>
      </div>
    </div>
  </div>
  <p v-else-if="state === ReadState.Loading" class="text-sm text-muted-foreground" role="status">Loading the entity…</p>
  <Card v-else-if="state === ReadState.Unavailable" :padding="Padding.Lg" v-bind="{ role: 'status' }">
    <p class="mb-3 text-sm">Could not load this entity.</p>
    <Button :variant="ButtonVariant.Outline" @click="load">Retry</Button>
  </Card>
  <Card v-else :padding="Padding.Sm">
    <EmptyState title="Entity not found" description="This entity is not in the workspace you have open.">
      <template #actions>
        <ConsoleLink :to="{ kind: PlaceKind.Entities }" class="text-sm text-primary hover:underline">
          All entities
        </ConsoleLink>
      </template>
    </EmptyState>
  </Card>
</template>
