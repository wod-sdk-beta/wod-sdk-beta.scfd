<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { RefreshCw } from 'lucide-vue-next';
import { Icon } from '@wod-sdk-beta/fe/foundation/icons';
import { Button, ButtonShape, ButtonVariant } from '@wod-sdk-beta/fe/presentation/actions';
import { EmptyState } from '@wod-sdk-beta/fe/presentation/display';
import { FilterSummary, SearchInput, SearchInputShape } from '@wod-sdk-beta/fe/presentation/forms';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { type ContentSourceOverviewModel, ContentSourceOverviewState, ContentSourceStatus } from '../../contracts';
import { type GlyphName, Glyph } from './PostGlyphs';
import ContentSourceFilterPills from './ContentSourceFilterPills.vue';
import ContentPublisherSection from './ContentPublisherSection.vue';
import ContentPublishersDialog from './ContentPublishersDialog.vue';
import ContentPublisherTile from './ContentPublisherTile.vue';
import { galleryPublishersOf, publisherElementId } from './ContentPublishers';
import { contentSourceRunState } from './ContentSourcePresentation';
import { useScfdConsole } from './ScfdConsole';
import { useContentSourcesView, type ContentSourcesGalleryState } from './UseContentSourcesView';
import { ContentSourceListSummaryLabels, GalleryView } from './ContentSourceWords';
import { ReadState } from './ReadState';
import { Size, Tone } from '@wod-sdk-beta/fe/foundation/styles';
import { ContentSourcesFilter } from './ContentSourcesFilter';

/** An overflow value that scrolls. @internal */
const ScrollableOverflow = /(auto|scroll)/;

/** The state filters, each with the source states it keeps. @internal */
const Filters = [
  { key: ContentSourcesFilter.All, label: 'All', icon: Glyph.All, keeps: () => true },
  {
    key: ContentSourcesFilter.Collecting,
    label: 'Running',
    icon: Glyph.History,
    keeps: (source: ContentSourceOverviewModel) =>
      contentSourceRunState(source) === ContentSourceOverviewState.Collecting,
  },
  {
    key: ContentSourcesFilter.NeedsAttention,
    label: 'Needs attention',
    icon: Glyph.Attention,
    keeps: (source: ContentSourceOverviewModel) =>
      contentSourceRunState(source) === ContentSourceOverviewState.NeedsAttention,
  },
  {
    key: ContentSourcesFilter.Healthy,
    label: 'Idle',
    icon: Glyph.Clock,
    keeps: (source: ContentSourceOverviewModel) => contentSourceRunState(source) === ContentSourceOverviewState.Healthy,
  },
  {
    key: ContentSourcesFilter.Idle,
    label: 'Manual or disabled',
    icon: Glyph.Section,
    keeps: (source: ContentSourceOverviewModel) => contentSourceRunState(source) === ContentSourceOverviewState.Idle,
  },
] as const;

/** The value of the one pill that limits the page to active sources. @internal */
const ActiveOnlyValue = 'active';

/** The one pill that limits the page to active sources. @internal */
const ActiveItems: readonly { value: string; label: string; icon: GlyphName }[] = [
  { value: ActiveOnlyValue, label: 'Active only', icon: Glyph.Active },
];

/** The media query of a visitor who asked for less motion. @internal */
const ReducedMotionQuery = '(prefers-reduced-motion: reduce)';

/** How a scroll moves: at once for reduced motion, else smoothly. @internal */
const ScrollBehaviors = { Instant: 'instant', Smooth: 'smooth' } as const;

/** The Sources page: publisher tiles, then a section per publisher as cards or rows, under one filter strip. */
defineOptions({ name: 'ContentSourcesGallery' });
const props = withDefaults(
  defineProps<{
    view?: GalleryView;
    /** A publisher to unfold and scroll to, by its id or `other`, as the menu's publisher link names it. */
    focusPublisher?: string;
    /** The host's URL state, when it persists this view in the address. */
    browseState?: ContentSourcesGalleryState;
  }>(),
  { view: GalleryView.Cards, focusPublisher: undefined, browseState: undefined },
);
const emit = defineEmits<{ 'update:browseState': [state: ContentSourcesGalleryState] }>();
const session = useScfdConsole();
const { overviews, overviewState, contentSourceListState, publishers, contentSources: sources } = session;
const saved = useContentSourcesView(session);
const search = computed({ get: () => saved.value.search, set: (value: string) => (saved.value.search = value) });
const filter = computed({
  get: () => saved.value.filter,
  set: (value: ContentSourcesFilter) => (saved.value.filter = value),
});
const activeOnly = computed({
  get: () => saved.value.activeOnly,
  set: (value: boolean) => (saved.value.activeOnly = value),
});
const collapsed = computed({
  get: () => saved.value.collapsed,
  set: (value: Set<string>) => (saved.value.collapsed = value),
});
/** The state filter and `Active only`, as their pill groups hold them. */
const filterModel = computed({
  get: () => [filter.value] as readonly string[],
  set: (values: readonly string[]) =>
    (filter.value = Filters.find(({ key }) => key === values[0])?.key ?? ContentSourcesFilter.All),
});
const activeModel = computed({
  get: () => (activeOnly.value ? [ActiveOnlyValue] : []) as readonly string[],
  set: (values: readonly string[]) => (activeOnly.value = values.includes(ActiveOnlyValue)),
});
const snapshot = computed<ContentSourcesGalleryState>(() => ({
  ...saved.value,
  collapsed: [...saved.value.collapsed].sort(),
}));
const element = ref<HTMLElement>();
let scroller: HTMLElement | null = null;
let restorePending = true;
let pendingPublisher = props.focusPublisher;
const publishersOpen = ref(false);
const unavailable = computed(
  () =>
    overviewState.value === ReadState.Unavailable ||
    (activeOnly.value && contentSourceListState.value === ReadState.Unavailable),
);
const stale = computed(
  () =>
    overviewState.value === ReadState.Stale || (activeOnly.value && contentSourceListState.value === ReadState.Stale),
);

const active = computed(
  () =>
    new Set(sources.value.filter((source) => source.status === ContentSourceStatus.Active).map((source) => source.id)),
);
const eligible = computed(() =>
  activeOnly.value ? overviews.value.filter((source) => active.value.has(source.contentSourceId)) : overviews.value,
);
const all = computed(() =>
  galleryPublishersOf(publishers.value, eligible.value).filter(
    (publisher) => !activeOnly.value || publisher.sources.length > 0,
  ),
);
/** Whether one publisher holds every source, so its summary tile would only repeat the sources. */
const single = computed(() => all.value.length <= 1);
const query = computed(() => search.value.trim().toLowerCase());
/** Whether search or a state filter narrows the page. */
const narrowed = computed(() => query.value !== '' || filter.value !== ContentSourcesFilter.All);
/** Whether anything hides a source: the search, a state, or `Active only`; clear is live only then. */
const filtered = computed(() => narrowed.value || activeOnly.value);
/** The count waits while the list first loads, and after a failed read with nothing to show. */
const counting = computed(() => overviewState.value === ReadState.Loading || unavailable.value);
/** The sources the search keeps, before the state filter, so each chip counts what it would show. */
const searched = computed(() =>
  eligible.value.filter((source) => {
    if (!query.value) return true;
    const publisher = publishers.value.find((item) => item.id === source.contentPublisherId);
    const texts = [source.name, source.key, source.url, publisher?.name ?? ''];
    return texts.some((text) => text.toLowerCase().includes(query.value));
  }),
);
/** Each state pill with the sources it would show; no count, but a stand-in, until the list is read. */
const chips = computed(() =>
  Filters.map((item) => ({
    value: item.key,
    label: item.label,
    icon: item.icon,
    ...(counting.value ? {} : { count: searched.value.filter((source) => item.keeps(source)).length }),
  })),
);
const kept = computed(() => {
  const keeps = (Filters.find((item) => item.key === filter.value) ?? Filters[0]).keeps;
  return new Set(searched.value.filter((source) => keeps(source)).map((source) => source.contentSourceId));
});
/** Each publisher with the sources it shows; a narrowed page drops the publishers with none. */
const shown = computed(() =>
  all.value
    .map((publisher) => ({
      publisher,
      sources: publisher.sources.filter((source) => kept.value.has(source.contentSourceId)),
    }))
    .filter((entry) => !narrowed.value || entry.sources.length > 0),
);
/** The busiest day across every source, so a busy source's chart reads taller than a quiet one's. */
const trendMax = computed(() => Math.max(1, ...overviews.value.flatMap((source) => source.newPostsDaily)));

function clearFilters() {
  search.value = '';
  filter.value = ContentSourcesFilter.All;
  activeOnly.value = false;
}

const refreshing = ref(false);
async function refresh() {
  refreshing.value = true;
  try {
    await session.refresh();
  } finally {
    refreshing.value = false;
  }
}

function toggle(key: string) {
  const next = new Set(collapsed.value);
  if (next.has(key)) next.delete(key);
  else next.add(key);
  collapsed.value = next;
}

/** Unfolds a publisher's section and scrolls to it. */
async function openPublisher(key: string, reveal = false) {
  if (reveal) {
    activeOnly.value = false;
    search.value = '';
    filter.value = ContentSourcesFilter.All;
  }
  if (collapsed.value.has(key)) toggle(key);
  await nextTick();
  const heading = document.getElementById(`${publisherElementId(key)}-title`);
  heading?.focus({ preventScroll: true });
  heading?.scrollIntoView({
    behavior: window.matchMedia?.(ReducedMotionQuery).matches ? ScrollBehaviors.Instant : ScrollBehaviors.Smooth,
    block: 'start',
  });
}

/** Restore only on entry or an explicit publisher navigation; background recovery must preserve browsing. */
async function restoreView() {
  if (!scroller || overviewState.value !== ReadState.Ready) return;
  const view = saved.value;
  await nextTick();
  if (saved.value !== view || overviewState.value !== ReadState.Ready || !scroller) return;
  if (pendingPublisher) {
    const publisher = pendingPublisher;
    pendingPublisher = undefined;
    restorePending = false;
    await openPublisher(publisher, true);
  } else if (restorePending) {
    restorePending = false;
    scroller.scrollTop = view.scrollTop;
  }
}

function readScroll() {
  if (scroller && !restorePending) saved.value.scrollTop = Math.round(scroller.scrollTop);
}

onMounted(() => {
  let parent = element.value?.parentElement;
  while (parent && !ScrollableOverflow.test(getComputedStyle(parent).overflowY)) parent = parent.parentElement;
  scroller = parent ?? (document.scrollingElement as HTMLElement | null);
  scroller?.addEventListener('scroll', readScroll, { passive: true });
  void restoreView();
});
onBeforeUnmount(() => {
  readScroll();
  scroller?.removeEventListener('scroll', readScroll);
});
watch(
  () => props.browseState,
  (state) => {
    if (!state || JSON.stringify(state) === JSON.stringify(snapshot.value)) return;
    const filter = Filters.some(({ key }) => key === state.filter)
      ? (state.filter as ContentSourcesFilter)
      : ContentSourcesFilter.All;
    Object.assign(saved.value, { ...state, filter, collapsed: new Set(state.collapsed) });
    restorePending = true;
    void restoreView();
  },
  { immediate: true },
);
watch(snapshot, (state) => {
  if (props.browseState) emit('update:browseState', state);
});
watch(
  saved,
  (_view, previous) => {
    if (scroller) previous.scrollTop = scroller.scrollTop;
    restorePending = true;
    pendingPublisher = props.focusPublisher;
    void restoreView();
  },
  { flush: 'sync' },
);
watch(
  () => props.focusPublisher,
  (key) => {
    pendingPublisher = key;
    void restoreView();
  },
);
watch(overviewState, () => void restoreView());
</script>

<template>
  <div ref="element" class="@container/filters flex flex-col gap-6" aria-label="Sources" role="region">
    <div class="flex flex-wrap items-center gap-2.5 desktop:flex-nowrap">
      <div class="min-w-[min(100%,15rem)] flex-1">
        <SearchInput
          v-model="search"
          :shape="SearchInputShape.Pill"
          :placeholder="`Search ${eligible.length} sources`"
          v-bind="{ 'aria-label': 'Search sources' }"
          is-clearable
        />
      </div>
      <ContentSourceFilterPills
        v-model="activeModel"
        label="Limit to active sources"
        :items="ActiveItems"
        class="shrink-0"
      />
      <div class="flex min-w-0 max-w-full">
        <ContentSourceFilterPills
          v-model="filterModel"
          label="Filter by state"
          :items="chips"
          :is-counting="counting"
          is-single
        />
      </div>
      <div class="ms-auto flex shrink-0 items-center gap-2.5">
        <Button :variant="ButtonVariant.Outline" @click="publishersOpen = true">Publishers</Button>
        <FilterSummary
          :matched="kept.size"
          :total="overviews.length"
          :is-filtered="filtered"
          :is-counting="counting"
          :labels="ContentSourceListSummaryLabels"
          :has-filters="false"
          v-bind="{ 'data-touch-change': 'compact-filter-summary' }"
          @clear="clearFilters"
        >
          <template #actions>
            <Tooltip content="Refresh sources">
              <Button
                :variant="ButtonVariant.Ghost"
                :tone="Tone.Neutral"
                :size="Size.Sm"
                :shape="ButtonShape.Circle"
                aria-label="Refresh sources"
                :is-disabled="refreshing"
                :aria-busy="refreshing || undefined"
                @click="refresh"
              >
                <Icon :icon="RefreshCw" :size="16" :class="refreshing && 'animate-spin motion-reduce:animate-none'" />
              </Button>
            </Tooltip>
          </template>
        </FilterSummary>
      </div>
    </div>

    <p v-if="overviewState === ReadState.Loading" class="text-sm text-muted-foreground" role="status">
      Loading sources…
    </p>
    <div
      v-else-if="unavailable"
      class="flex flex-wrap items-center gap-3 rounded-2xl border border-border p-4"
      role="status"
    >
      <p>Could not load the source list.</p>
      <Button :variant="ButtonVariant.Outline" @click="session.refresh">Retry sources</Button>
    </div>
    <div v-else-if="!overviews.length" class="rounded-2xl border border-border bg-card p-2">
      <EmptyState
        title="No sources yet"
        description="Sources arrive with SCFD's readers, one adapter release each; nothing is typed in here."
      />
    </div>
    <template v-else>
      <div v-if="stale" class="flex flex-wrap items-center gap-3 text-sm text-muted-foreground" role="status">
        <p>Showing the last source list. The latest refresh failed.</p>
        <Button :variant="ButtonVariant.Outline" @click="session.refresh">Retry sources</Button>
      </div>
      <h2 v-if="shown.length" id="content-publishers-heading" class="text-lg font-semibold">Content Publishers</h2>
      <section v-if="!single" aria-labelledby="content-publishers-heading" class="flex min-w-0 flex-col gap-3">
        <ul
          class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-4"
          aria-labelledby="content-publishers-heading"
        >
          <li v-for="entry in shown" :key="entry.publisher.key" class="flex min-w-0">
            <ContentPublisherTile
              class="flex-1"
              :publisher="entry.publisher"
              :matching-count="narrowed ? entry.sources.length : undefined"
              @open="openPublisher(entry.publisher.key)"
            />
          </li>
        </ul>
      </section>
      <EmptyState v-if="!shown.length" title="No source matches" description="Try changing the filters.">
        <template #actions>
          <Button :variant="ButtonVariant.Outline" @click="clearFilters">Clear filters</Button>
        </template>
      </EmptyState>
      <div v-else class="flex flex-col gap-7">
        <ContentPublisherSection
          v-for="entry in shown"
          :key="entry.publisher.key"
          :publisher="entry.publisher"
          :sources="entry.sources"
          :view="props.view"
          :trend-max="trendMax"
          :is-expanded="!collapsed.has(entry.publisher.key)"
          :is-bare="single && !entry.publisher.model"
          @toggle="toggle(entry.publisher.key)"
        />
      </div>
    </template>
    <ContentPublishersDialog v-model:open="publishersOpen" />
  </div>
</template>
