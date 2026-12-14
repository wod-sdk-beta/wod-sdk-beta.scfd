import { getCurrentInstance, onBeforeUnmount, onMounted, watch, type Ref } from 'vue';
import {
  ContentSourcePostFilterKeys,
  ContentSourcePostSorts,
  type ContentSourcePostFilters,
  type ContentSourcePostSortType,
} from '../../contracts';

/** The query keys the source filter bar owns; every other key of the address is left alone. */
export const ContentSourceFilterAddressKeys: readonly string[] = ['q', ...ContentSourcePostFilterKeys, 'sort'];

/** The filter bar's state the address mirrors. */
export interface ContentSourceFilterAddressState {
  readonly search: Ref<string>;
  readonly filters: Ref<ContentSourcePostFilters>;
  readonly sort: Ref<ContentSourcePostSortType>;
}

type AddressQuery = Readonly<Record<string, unknown>>;

/** The part of a host's Vue Router this reads, found on the app without this package depending on the router. */
interface AddressRouter {
  readonly currentRoute: Readonly<
    Ref<{ readonly query: AddressQuery; readonly hash?: string; readonly matched: readonly unknown[] }>
  >;
  replace(to: { query: Record<string, string | string[]>; hash?: string }): Promise<unknown>;
}

/** The non-empty strings a query value holds, whether it is one value, a repeated key or a bare key (none). */
function textsOf(value: unknown): string[] {
  return (Array.isArray(value) ? value : [value]).filter(
    (part): part is string => typeof part === 'string' && part !== '',
  );
}

/** The owned keys' values as one text to compare, whatever form they come in; empty keys are left out. */
function comparable(query: AddressQuery): string {
  return JSON.stringify(
    [...ContentSourceFilterAddressKeys]
      .sort()
      .map((key) => [key, [...textsOf(query[key])].sort()] as const)
      .filter(([, values]) => values.length > 0),
  );
}

/** The query values the state writes: the search trimmed, each chosen key, and the sort unless it is the default. */
function queryOf(state: ContentSourceFilterAddressState): Record<string, string[]> {
  const query: Record<string, string[]> = {};
  const search = state.search.value.trim();
  if (search) query.q = [search];
  for (const key of ContentSourcePostFilterKeys) {
    const values = state.filters.value[key] ?? [];
    if (values.length) query[key] = [...values];
  }
  if (state.sort.value !== ContentSourcePostSorts[0]) query.sort = [state.sort.value];
  return query;
}

/** Takes the search, filters and sort an address's query holds; a query with none reads as none. */
function readInto(state: ContentSourceFilterAddressState, query: AddressQuery): void {
  state.search.value = textsOf(query.q)[0] ?? '';
  state.filters.value = Object.fromEntries(
    ContentSourcePostFilterKeys.map((key) => [key, [...new Set(textsOf(query[key]))]] as const).filter(
      ([, values]) => values.length > 0,
    ),
  );
  const sort = textsOf(query.sort)[0];
  state.sort.value = (ContentSourcePostSorts as readonly string[]).includes(sort ?? '')
    ? (sort as ContentSourcePostSortType)
    : ContentSourcePostSorts[0]!;
}

/** The current address's query, as repeated keys. */
function windowQuery(): Record<string, string[]> {
  const params = new URLSearchParams(window.location.search);
  return Object.fromEntries([...new Set(params.keys())].map((key) => [key, params.getAll(key)]));
}

/** Keeps the source filter bar in its address, owning `q`, `type`, `section`, `language`, `availability` and `sort`. */
export function bindContentSourceFilterAddress(state: ContentSourceFilterAddressState): void {
  if (typeof window === 'undefined') return;
  const router = getCurrentInstance()?.appContext.config.globalProperties.$router as AddressRouter | undefined;
  const page = router?.currentRoute.value.matched.at(-1);
  const here = () => !router || router.currentRoute.value.matched.at(-1) === page;
  const addressQuery = (): AddressQuery => (router ? router.currentRoute.value.query : windowQuery());
  let writing = 0;

  function write(owned: Record<string, string[]>) {
    const others = Object.entries(addressQuery()).filter(([key]) => !ContentSourceFilterAddressKeys.includes(key));
    if (router) {
      const query: Record<string, string | string[]> = {};
      for (const [key, value] of others) {
        const texts = textsOf(value);
        if (texts.length) query[key] = texts.length === 1 ? texts[0]! : texts;
      }
      for (const [key, values] of Object.entries(owned)) query[key] = values.length === 1 ? values[0]! : values;
      writing += 1;
      const hash = router.currentRoute.value.hash;
      void router.replace({ query, ...(hash ? { hash } : {}) }).finally(() => {
        writing -= 1;
      });
      return;
    }
    const url = new URL(window.location.href);
    for (const key of ContentSourceFilterAddressKeys) url.searchParams.delete(key);
    for (const [key, values] of Object.entries(owned)) for (const value of values) url.searchParams.append(key, value);
    window.history.replaceState(window.history.state, '', url);
  }

  const held = () => comparable(queryOf(state));
  const addressed = () => comparable(addressQuery());
  if (addressed() !== comparable({})) readInto(state, addressQuery());
  else if (held() !== addressed()) write(queryOf(state));

  watch(held, () => {
    if (here() && addressed() !== held()) write(queryOf(state));
  });
  function follow() {
    if (here() && writing === 0 && addressed() !== held()) readInto(state, addressQuery());
  }
  if (router) watch(addressed, follow);
  else {
    onMounted(() => window.addEventListener('popstate', follow));
    onBeforeUnmount(() => window.removeEventListener('popstate', follow));
  }
  onBeforeUnmount(() => {
    if (here() && addressed() !== comparable({})) write({});
  });
}
