import {
  computed,
  onBeforeUnmount,
  onMounted,
  onScopeDispose,
  ref,
  shallowRef,
  watch,
  type ComponentPublicInstance,
  type MaybeRefOrGetter,
} from 'vue';
import {
  cursorPaging,
  LoadMoreState,
  useLoadMore,
  type LoadMoreSnapshot,
} from '@wow-two-beta/fe/foundation/virtualization';
import {
  type SourceOverviewModel,
  type SourcePostFilters,
  type SourcePostModel,
  type SourcePostPage,
  SourcePostSort,
} from '../../contracts';
import { useScfdConsole, type ScfdConsole } from './ScfdConsole';
import { LoadMorePhase } from './LoadMorePhase';

/** The smallest page the list asks for when the server names none (posts). @internal */
const DefaultMinimumPageSize = 30;

/** The largest page the list asks for when the server names none (posts). @internal */
const DefaultMaximumPageSize = 90;

interface PostSelection {
  filters: SourcePostFilters;
  sort: SourcePostSort;
}

/** The selection without empty lists, so the same choice always reads as the same query. */
export function withoutEmptyFilters(filters: SourcePostFilters): SourcePostFilters {
  return Object.fromEntries(Object.entries(filters).filter(([, values]) => values && values.length > 0));
}

/** Whether two selections choose the same values, whatever their order. */
export function sameFilters(a: SourcePostFilters, b: SourcePostFilters): boolean {
  const keyed = (filters: SourcePostFilters) =>
    JSON.stringify(
      Object.entries(withoutEmptyFilters(filters))
        .map(([key, values]) => [key, [...(values ?? [])].sort()] as const)
        .sort(([a], [b]) => a.localeCompare(b)),
    );
  return keyed(a) === keyed(b);
}

/** A page's facts without its posts — facets, totals, page sizes. Kept across a reset so the chips stay. */
export type SourcePostFacts = Omit<SourcePostPage, 'items' | 'nextCursor'>;

/** What the list shows: one object, so a source switch or a filter change resets the loader once. */
interface PostView extends PostSelection {
  connection: number;
  containerId: string | null | undefined;
  sourceId: string;
  search: string;
}

interface BrowseSnapshot extends PostSelection {
  search: string;
  displayedFilters: SourcePostFilters;
  loader?: LoadMoreSnapshot<SourcePostModel, string, SourcePostFacts>;
}

const SearchDelayMs = 250;

// View data never outlives its console/client, and containers cannot share a source's remembered results.
const snapshots = new WeakMap<ScfdConsole, WeakMap<object, Map<string, BrowseSnapshot>>>();
// A connection's number joins the query, so a new client reloads even when the source and filters match.
const connections = new WeakMap<object, number>();
let connectionCount = 0;

function storeFor(session: ScfdConsole) {
  const client = session.client.value;
  if (!client) return new Map<string, BrowseSnapshot>();
  let clients = snapshots.get(session);
  if (!clients) snapshots.set(session, (clients = new WeakMap()));
  let store = clients.get(client);
  if (!store) clients.set(client, (store = new Map()));
  return store;
}

function connectionOf(client: object | null) {
  if (!client) return 0;
  let id = connections.get(client);
  if (id === undefined) connections.set(client, (id = ++connectionCount));
  return id;
}

/**
 * A source's posts through `useLoadMore`: search (250 ms debounce), the general multi-value filters and the sort select
 * the collection, and a change resets it. Browsing is remembered per source when a post or another tab opens and comes back on return; the
 * head refreshes on that return, on tab focus and when the source's last collection changes — never on a timer.
 */
export function useSourcePostPages(
  source: () => SourceOverviewModel,
  list: MaybeRefOrGetter<Element | ComponentPublicInstance | null | undefined>,
  layout: () => 'list' | 'grid' = () => 'list',
) {
  const session = useScfdConsole();
  const search = ref('');
  const selected = shallowRef<PostSelection>({ filters: {}, sort: SourcePostSort.Posted });
  /** Key → the values chosen; a new selection with the same values leaves the list as it is. */
  const filters = computed({
    get: () => selected.value.filters,
    set: (value: SourcePostFilters) => {
      if (!sameFilters(value, selected.value.filters))
        selected.value = { ...selected.value, filters: withoutEmptyFilters(value) };
    },
  });
  const sort = computed({
    get: () => selected.value.sort,
    set: (value: SourcePostSort) => {
      if (value !== selected.value.sort) selected.value = { ...selected.value, sort: value };
    },
  });
  /** The filters of the posts on screen, which trail `filters` until the new first page lands. */
  const displayedFilters = shallowRef<SourcePostFilters>({});
  /** The last page's facts; kept while a reset loads, so the chips and counts never blank out. */
  const page = shallowRef<SourcePostFacts>();
  const term = computed(() => search.value.trim());
  const view = shallowRef<PostView>(viewOf());
  let store: Map<string, BrowseSnapshot> | undefined;
  let key = '';
  let restoring = false;
  let delay: ReturnType<typeof setTimeout> | undefined;

  function viewOf(): PostView {
    return {
      connection: connectionOf(session.client.value),
      containerId: session.containerId.value,
      sourceId: source().sourceId,
      search: term.value,
      ...selected.value,
    };
  }
  function apply() {
    clearTimeout(delay);
    view.value = viewOf();
  }

  /** Takes the remembered search, filters and facts of the current source before the loader reads its key. */
  function restore() {
    store = storeFor(session);
    key = `${session.containerId.value}/${source().sourceId}`;
    const saved = store.get(key);
    restoring = true;
    search.value = saved?.search ?? '';
    selected.value = { filters: saved?.filters ?? {}, sort: saved?.sort ?? SourcePostSort.Posted };
    displayedFilters.value = saved?.displayedFilters ?? {};
    page.value = saved?.loader?.meta;
    restoring = false;
    apply();
    return saved?.loader;
  }
  const initial = restore();

  const loader = useLoadMore<SourcePostModel, string, SourcePostFacts>({
    source: cursorPaging(async ({ cursor, limit, signal }) => {
      const shown = view.value;
      const result = await session.querySourcePosts(
        shown.sourceId,
        { search: shown.search, filters: shown.filters, sort: shown.sort, ...(cursor ? { cursor } : {}), limit },
        signal,
      );
      if (!result.ok) return result;
      if (cursor === null && !signal.aborted) displayedFilters.value = shown.filters;
      const { items, nextCursor, ...facts } = result.value;
      return { ok: true as const, value: { items, next: nextCursor ?? null, total: facts.matched, meta: facts } };
    }),
    key: (post) => post.postId,
    list,
    query: () => view.value,
    isEnabled: () => Boolean(session.client.value),
    pageSizes: () => ({
      minimum: page.value?.defaultPageSize ?? DefaultMinimumPageSize,
      maximum: page.value?.maxPageSize ?? DefaultMaximumPageSize,
    }),
    layout,
    estimatedRowHeight: 64,
    cardAspectRatio: 4 / 5,
    // Rotating media URLs are ignored: only a new revision or a state change replaces a post on screen.
    isSameItem: (current, next) =>
      current.revision === next.revision &&
      current.lastChangedAt === next.lastChangedAt &&
      current.state === next.state &&
      current.eventTiming === next.eventTiming,
    focusTarget: (element) => element.querySelector<HTMLElement>('[data-post-link]'),
    onFailure: (failure, phase) =>
      session.reportReadFailure(
        phase === LoadMorePhase.Next
          ? 'Could not load more posts.'
          : phase === LoadMorePhase.Head
            ? 'Could not update posts.'
            : "Could not load this source's posts.",
        failure,
      ),
    ...(initial ? { initial } : {}),
  });

  watch(loader.meta, (meta) => {
    if (meta) page.value = meta;
  });
  watch(
    term,
    (text) => {
      if (restoring) return;
      clearTimeout(delay);
      if (text !== view.value.search) delay = setTimeout(apply, SearchDelayMs);
    },
    { flush: 'sync' },
  );
  watch(
    selected,
    () => {
      if (!restoring) apply();
    },
    { flush: 'sync' },
  );

  function remember() {
    if (!store || !key) return;
    const state = loader.state.value;
    const settled = state !== LoadMoreState.FirstLoad && state !== LoadMoreState.Unavailable;
    store.set(key, {
      search: search.value,
      ...selected.value,
      displayedFilters: displayedFilters.value,
      ...(settled ? { loader: loader.snapshot() } : {}),
    });
  }
  // Getters, not the client's shallow ref: a shallow ref in the sources makes the watcher run on every change of
  // `source()`, so each overview refresh would replay this switch and reset the list.
  watch(
    [() => source().sourceId, () => session.client.value, () => session.containerId.value],
    () => {
      remember();
      restore();
    },
    { flush: 'sync' },
  );
  // Until run events arrive over SignalR, a new or finished run refreshes the head: the source's last collection, or any
  // section's last run of any kind, so a finished Post Content Processing run refreshes the Processed tab too. The section key is one
  // string, since a new array on each overview poll would fire every time.
  watch(
    [
      () => source().lastPostFollowUpCapture?.runId,
      () => source().lastPostFollowUpCapture?.status,
      () =>
        source()
          .sections.map((section) => `${section.lastRun?.runId ?? ''}:${section.lastRun?.status ?? ''}`)
          .join('|'),
    ],
    () => void loader.refreshHead(),
  );
  // A restored list was read before the reader left; reading its head again is the refresh on open.
  onMounted(() => {
    if (loader.state.value !== LoadMoreState.FirstLoad) void loader.refreshHead();
  });
  onBeforeUnmount(remember);
  onScopeDispose(() => clearTimeout(delay));

  /** Chooses a key's values; an empty list removes the key. */
  function setFilter(key: string, values: readonly string[]) {
    filters.value = { ...filters.value, [key]: values };
  }

  function clearFilters() {
    if (Object.keys(filters.value).length) selected.value = { ...selected.value, filters: {} };
  }

  return { search, filters, sort, displayedFilters, page, loader, setFilter, clearFilters };
}
