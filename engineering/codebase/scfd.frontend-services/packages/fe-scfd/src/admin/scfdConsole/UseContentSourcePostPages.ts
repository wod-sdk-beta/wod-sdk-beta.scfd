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
  LoadMorePhase,
  LoadMoreStateExtensions,
} from '@wod-sdk-beta/fe/foundation/virtualization';
import {
  type ContentSourceOverviewModel,
  type ContentSourcePostFilters,
  type ContentSourcePostModel,
  type ContentSourcePostPage,
  ContentSourcePostSortType,
} from '../../contracts';
import { useScfdConsole, type ScfdConsole } from './ScfdConsole';
import { consoleLanguage, consoleTexts, type ConsoleLanguage } from './ConsoleLanguage';
import { useLanguageListRead } from './UseLanguageRead';

/** The smallest page the list asks for when the server names none (posts). @internal */
const DefaultMinimumPageSize = 30;

/** The largest page the list asks for when the server names none (posts). @internal */
const DefaultMaximumPageSize = 90;

interface PostSelection {
  filters: ContentSourcePostFilters;
  sort: ContentSourcePostSortType;
}

/** The selection without empty lists, so the same choice always reads as the same query. */
export function withoutEmptyFilters(filters: ContentSourcePostFilters): ContentSourcePostFilters {
  return Object.fromEntries(Object.entries(filters).filter(([, values]) => values && values.length > 0));
}

/** Whether two selections choose the same values, whatever their order. */
export function sameFilters(a: ContentSourcePostFilters, b: ContentSourcePostFilters): boolean {
  const keyed = (filters: ContentSourcePostFilters) =>
    JSON.stringify(
      Object.entries(withoutEmptyFilters(filters))
        .map(([key, values]) => [key, [...(values ?? [])].sort()] as const)
        .sort(([a], [b]) => a.localeCompare(b)),
    );
  return keyed(a) === keyed(b);
}

/** A page's facts without its posts — facets, totals, page sizes. Kept across a reset so the chips stay. */
export type ContentSourcePostFacts = Omit<ContentSourcePostPage, 'items' | 'nextCursor'>;

/** What the list shows: one object, so a source switch or a filter change resets the loader once. */
interface PostView extends PostSelection {
  connection: number;
  contentSourceId: string;
  search: string;
}

interface BrowseSnapshot extends PostSelection {
  search: string;
  /** The language the posts were read in. */
  language: ConsoleLanguage;
  displayedFilters: ContentSourcePostFilters;
  loader?: LoadMoreSnapshot<ContentSourcePostModel, string, ContentSourcePostFacts>;
}

const SearchDelayMs = 250;

// View data never outlives its console/client.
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

/** A source's posts through `useLoadMore`: search, filters and sort select the collection, and a change resets it. */
export function useContentSourcePostPages(
  source: () => ContentSourceOverviewModel,
  list: MaybeRefOrGetter<Element | ComponentPublicInstance | null | undefined>,
  layout: () => 'list' | 'grid' = () => 'list',
) {
  const session = useScfdConsole();
  const search = ref('');
  const selected = shallowRef<PostSelection>({ filters: {}, sort: ContentSourcePostSortType.Posted });
  /** Key → the values chosen; a new selection with the same values leaves the list as it is. */
  const filters = computed({
    get: () => selected.value.filters,
    set: (value: ContentSourcePostFilters) => {
      if (!sameFilters(value, selected.value.filters))
        selected.value = { ...selected.value, filters: withoutEmptyFilters(value) };
    },
  });
  const sort = computed({
    get: () => selected.value.sort,
    set: (value: ContentSourcePostSortType) => {
      if (value !== selected.value.sort) selected.value = { ...selected.value, sort: value };
    },
  });
  /** The filters of the posts on screen, which trail `filters` until the new first page lands. */
  const displayedFilters = shallowRef<ContentSourcePostFilters>({});
  /** The last page's facts; kept while a reset loads, so the chips and counts never blank out. */
  const page = shallowRef<ContentSourcePostFacts>();
  const term = computed(() => search.value.trim());
  const view = shallowRef<PostView>(viewOf());
  let store: Map<string, BrowseSnapshot> | undefined;
  let key = '';
  let restoring = false;
  let delay: ReturnType<typeof setTimeout> | undefined;

  function viewOf(): PostView {
    return {
      connection: connectionOf(session.client.value),
      contentSourceId: source().contentSourceId,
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
    key = source().contentSourceId;
    const saved = store.get(key);
    restoring = true;
    search.value = saved?.search ?? '';
    selected.value = { filters: saved?.filters ?? {}, sort: saved?.sort ?? ContentSourcePostSortType.Posted };
    displayedFilters.value = saved?.displayedFilters ?? {};
    page.value = saved?.loader?.meta;
    restoring = false;
    apply();
    return saved;
  }
  const restored = restore();

  const pages = cursorPaging<ContentSourcePostModel, string, ContentSourcePostFacts>(
    async ({ cursor, limit, signal }) => {
      const shown = view.value;
      const result = await session.queryContentSourcePosts(
        shown.contentSourceId,
        { search: shown.search, filters: shown.filters, sortType: shown.sort, ...(cursor ? { cursor } : {}), limit },
        signal,
      );
      if (!result.ok) return result;
      if (cursor === null && !signal.aborted) displayedFilters.value = shown.filters;
      const { items, nextCursor, ...facts } = result.value;
      return { ok: true as const, value: { items, next: nextCursor ?? null, total: facts.matched, meta: facts } };
    },
  );
  const keyOf = (post: ContentSourcePostModel) => post.postId;
  const pageSizes = () => ({
    minimum: page.value?.defaultPageSize ?? DefaultMinimumPageSize,
    maximum: page.value?.maxPageSize ?? DefaultMaximumPageSize,
  });
  const loader = useLoadMore<ContentSourcePostModel, string, ContentSourcePostFacts>({
    source: pages,
    key: keyOf,
    list,
    query: () => view.value,
    isEnabled: () => Boolean(session.client.value),
    pageSizes,
    layout,
    estimatedRowHeight: 64,
    cardAspectRatio: 4 / 5,
    // Rotating media URLs are ignored: only a new revision, state or label replaces a post on screen.
    isSameItem: (current, next) =>
      current.revision === next.revision &&
      current.lastUpdatedAt === next.lastUpdatedAt &&
      current.status === next.status &&
      current.eventTimingType === next.eventTimingType &&
      current.publisherCategory === next.publisherCategory,
    focusTarget: (element) => element.querySelector<HTMLElement>('[data-post-link]'),
    onFailure: (failure, phase) => {
      const texts = consoleTexts().posts.loadFailures;
      session.reportReadFailure(
        phase === LoadMorePhase.Next ? texts.more : phase === LoadMorePhase.Head ? texts.update : texts.first,
        failure,
      );
    },
    ...(restored?.loader ? { initial: restored.loader } : {}),
  });
  const { readAgain } = useLanguageListRead(loader, pages, keyOf, pageSizes);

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
    const settled = LoadMoreStateExtensions.isSettled(state);
    store.set(key, {
      search: search.value,
      ...selected.value,
      displayedFilters: displayedFilters.value,
      language: consoleLanguage(),
      ...(settled ? { loader: loader.snapshot() } : {}),
    });
  }
  // Getters, not the client's shallow ref: a shallow ref replays this watcher on every `source()` change.
  watch(
    [() => source().contentSourceId, () => session.client.value],
    () => {
      remember();
      restore();
    },
    { flush: 'sync' },
  );
  // A new or finished run of the source refreshes the head, as the summary does.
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
    if (loader.state.value === LoadMoreState.FirstLoad) return;
    void (restored?.language === consoleLanguage() ? loader.refreshHead() : readAgain());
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
