<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { RefreshCw } from 'lucide-vue-next';
import { Icon } from '@wow-two-beta/fe/foundation/icons';
import { Button } from '@wow-two-beta/fe/presentation/actions';
import { EmptyState } from '@wow-two-beta/fe/presentation/display';
import { FilterSummary, SearchInput } from '@wow-two-beta/fe/presentation/forms';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import type { SourceOverviewModel } from '../../contracts';
import type { GlyphName } from './PostGlyphs';
import SourceFilterPills from './SourceFilterPills.vue';
import SourceGroupSection from './SourceGroupSection.vue';
import SourceGroupsDialog from './SourceGroupsDialog.vue';
import SourceGroupTile from './SourceGroupTile.vue';
import { galleryGroupsOf, groupElementId } from './SourceGroups';
import { useScfdConsole } from './ScfdConsole';
import { useSourcesView, type SourcesGalleryState } from './UseSourcesView';
import { SourceListSummaryLabels, type GalleryView } from './SourceWords';

/** The state filters, each with the source states it keeps. @internal */
const Filters = [
  { key: 'all', label: 'All', icon: 'all', keeps: () => true },
  {
    key: 'collecting',
    label: 'Running',
    icon: 'history',
    keeps: (source: SourceOverviewModel) => source.state === 'collecting',
  },
  {
    key: 'needsAttention',
    label: 'Needs attention',
    icon: 'attention',
    keeps: (source: SourceOverviewModel) => source.state === 'needsAttention',
  },
  { key: 'healthy', label: 'Idle', icon: 'clock', keeps: (source: SourceOverviewModel) => source.state === 'healthy' },
  {
    key: 'idle',
    label: 'Manual or disabled',
    icon: 'section',
    keeps: (source: SourceOverviewModel) => source.state === 'idle',
  },
] as const;

/** The one pill that limits the page to active sources. @internal */
const ActiveItems: readonly { value: string; label: string; icon: GlyphName }[] = [
  { value: 'active', label: 'Active only', icon: 'active' },
];

/**
 * The Sources page, built as Wheelhouse's Products page: the groups first — each a tile with its source count,
 * description, read methods, one pill and a 14-day chart, a click scrolling to its sources — then a collapsible section
 * per group, as a three-column grid of cards or a bordered list of rows. Search and the state filters narrow both;
 * a narrowed page keeps only the groups with a match. Sources in no group come last, under `Other`. A page with a single
 * named group keeps its heading above the sources; only a lone ungrouped section omits the separator.
 *
 * The filter bar is one strip on desktop, wrapping below it: the search, the `Active only` pill and the state pills,
 * each a pill group in its own track (the state pills scroll sideways when the strip is short), then Groups and the
 * filter summary — `12 of 40 sources`, the icon-only refresh, and clear, which empties the search, the state and
 * `Active only`.
 */
defineOptions({ name: 'SourcesGallery' });
const props = withDefaults(
  defineProps<{
    view?: GalleryView;
    /** A group to unfold and scroll to, by its id or `other`, as the menu's group link names it. */
    focusGroup?: string;
    /** The host's URL state, when it persists this view in the address. */
    browseState?: SourcesGalleryState;
  }>(),
  { view: 'cards', focusGroup: undefined, browseState: undefined },
);
const emit = defineEmits<{ 'update:browseState': [state: SourcesGalleryState] }>();
const session = useScfdConsole();
const { overviews, overviewState, sourceListState, groups, sources } = session;
const saved = useSourcesView(session);
const search = computed({ get: () => saved.value.search, set: (value: string) => (saved.value.search = value) });
const filter = computed({ get: () => saved.value.filter, set: (value: string) => (saved.value.filter = value) });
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
  set: (values: readonly string[]) => (filter.value = values[0] ?? 'all'),
});
const activeModel = computed({
  get: () => (activeOnly.value ? ['active'] : []) as readonly string[],
  set: (values: readonly string[]) => (activeOnly.value = values.includes('active')),
});
const snapshot = computed<SourcesGalleryState>(() => ({
  ...saved.value,
  collapsed: [...saved.value.collapsed].sort(),
}));
const element = ref<HTMLElement>();
let scroller: HTMLElement | null = null;
let restorePending = true;
let pendingGroup = props.focusGroup;
const groupsOpen = ref(false);
const unavailable = computed(
  () => overviewState.value === 'unavailable' || (activeOnly.value && sourceListState.value === 'unavailable'),
);
const stale = computed(
  () => overviewState.value === 'stale' || (activeOnly.value && sourceListState.value === 'stale'),
);

const active = computed(
  () =>
    new Set(
      sources.value
        .filter(
          (source) => source.state === 'active' && (source.permission === 'open' || source.permission === 'granted'),
        )
        .map((source) => source.id),
    ),
);
const eligible = computed(() =>
  activeOnly.value ? overviews.value.filter((source) => active.value.has(source.sourceId)) : overviews.value,
);
const all = computed(() =>
  galleryGroupsOf(groups.value, eligible.value).filter((group) => !activeOnly.value || group.sources.length > 0),
);
/** Whether one group holds every source, so its summary tile would only repeat the sources. */
const single = computed(() => all.value.length <= 1);
const query = computed(() => search.value.trim().toLowerCase());
/** Whether search or a state filter narrows the page. */
const narrowed = computed(() => query.value !== '' || filter.value !== 'all');
/** Whether anything hides a source: the search, a state, or `Active only`; clear is live only then. */
const filtered = computed(() => narrowed.value || activeOnly.value);
/** The count waits while the list first loads, and after a failed read with nothing to show. */
const counting = computed(() => overviewState.value === 'loading' || unavailable.value);
/** The sources the search keeps, before the state filter, so each chip counts what it would show. */
const searched = computed(() =>
  eligible.value.filter((source) => {
    if (!query.value) return true;
    const group = groups.value.find((item) => item.id === source.groupId);
    const texts = [source.name, source.handle, group?.name ?? '', group?.shortName ?? ''];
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
  return new Set(searched.value.filter((source) => keeps(source)).map((source) => source.sourceId));
});
/** Each group with the sources it shows; a narrowed page drops the groups with none. */
const shown = computed(() =>
  all.value
    .map((group) => ({ group, sources: group.sources.filter((source) => kept.value.has(source.sourceId)) }))
    .filter((entry) => !narrowed.value || entry.sources.length > 0),
);
/** The busiest day across every source, so a busy source's chart reads taller than a quiet one's. */
const trendMax = computed(() => Math.max(1, ...overviews.value.flatMap((source) => source.newPostsDaily)));

function clearFilters() {
  search.value = '';
  filter.value = 'all';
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

/** Unfolds a group's section and scrolls to it. */
async function openGroup(key: string, reveal = false) {
  if (reveal) {
    activeOnly.value = false;
    search.value = '';
    filter.value = 'all';
  }
  if (collapsed.value.has(key)) toggle(key);
  await nextTick();
  const heading = document.getElementById(`${groupElementId(key)}-title`);
  heading?.focus({ preventScroll: true });
  heading?.scrollIntoView({
    behavior: window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 'instant' : 'smooth',
    block: 'start',
  });
}

/** Restore only on entry or an explicit group navigation; background recovery must preserve browsing. */
async function restoreView() {
  if (!scroller || overviewState.value !== 'ready') return;
  const view = saved.value;
  await nextTick();
  if (saved.value !== view || overviewState.value !== 'ready' || !scroller) return;
  if (pendingGroup) {
    const group = pendingGroup;
    pendingGroup = undefined;
    restorePending = false;
    await openGroup(group, true);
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
  while (parent && !/(auto|scroll)/.test(getComputedStyle(parent).overflowY)) parent = parent.parentElement;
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
    const filter = Filters.some(({ key }) => key === state.filter) ? state.filter : 'all';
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
    pendingGroup = props.focusGroup;
    void restoreView();
  },
  { flush: 'sync' },
);
watch(
  () => props.focusGroup,
  (key) => {
    pendingGroup = key;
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
          :placeholder="`Search ${eligible.length} sources`"
          v-bind="{ 'aria-label': 'Search sources' }"
          class="[&>input]:rounded-full [&>button]:rounded-full"
          is-clearable
        />
      </div>
      <SourceFilterPills v-model="activeModel" label="Limit to active sources" :items="ActiveItems" />
      <div class="flex min-w-0 max-w-full">
        <SourceFilterPills
          v-model="filterModel"
          label="Filter by state"
          :items="chips"
          :is-counting="counting"
          is-single
        />
      </div>
      <div class="ms-auto flex shrink-0 items-center gap-2.5">
        <Button variant="outline" @click="groupsOpen = true">Groups</Button>
        <FilterSummary
          :matched="kept.size"
          :total="overviews.length"
          :is-filtered="filtered"
          :is-counting="counting"
          :labels="SourceListSummaryLabels"
          :has-filters="false"
          @clear="clearFilters"
        >
          <template #actions>
            <Tooltip content="Refresh sources">
              <Button
                variant="ghost"
                tone="neutral"
                size="sm"
                shape="circle"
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

    <p v-if="overviewState === 'loading'" class="text-sm text-muted-foreground" role="status">Loading sources…</p>
    <div
      v-else-if="unavailable"
      class="flex flex-wrap items-center gap-3 rounded-2xl border border-border p-4"
      role="status"
    >
      <p>Could not load the source list.</p>
      <Button variant="outline" @click="session.refresh">Retry sources</Button>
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
        <Button variant="outline" @click="session.refresh">Retry sources</Button>
      </div>
      <!-- `relative` anchors the sr-only heading: unanchored, it sits at its static place against the page root and,
           below the fold, makes the whole document scroll (WebKit, 15px at phone sizes). -->
      <section v-if="!single" aria-labelledby="source-groups-heading" class="relative flex min-w-0 flex-col gap-3">
        <h2 id="source-groups-heading" class="sr-only">Groups</h2>
        <ul class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3 2xl:grid-cols-4" aria-labelledby="source-groups-heading">
          <li v-for="entry in shown" :key="entry.group.key" class="flex min-w-0">
            <SourceGroupTile
              class="flex-1"
              :group="entry.group"
              :matching-count="narrowed ? entry.sources.length : undefined"
              @open="openGroup(entry.group.key)"
            />
          </li>
        </ul>
      </section>
      <EmptyState v-if="!shown.length" title="No source matches" description="Try changing the filters.">
        <template #actions>
          <Button variant="outline" @click="clearFilters">Clear filters</Button>
        </template>
      </EmptyState>
      <div v-else class="flex flex-col gap-7">
        <SourceGroupSection
          v-for="entry in shown"
          :key="entry.group.key"
          :group="entry.group"
          :sources="entry.sources"
          :view="props.view"
          :trend-max="trendMax"
          :is-expanded="!collapsed.has(entry.group.key)"
          :is-bare="single && !entry.group.group"
          @toggle="toggle(entry.group.key)"
        />
      </div>
    </template>
    <SourceGroupsDialog v-model:open="groupsOpen" />
  </div>
</template>
