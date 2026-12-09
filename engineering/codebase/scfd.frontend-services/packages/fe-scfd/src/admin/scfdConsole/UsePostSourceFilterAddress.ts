import { getCurrentInstance, onBeforeUnmount, onMounted, watch, type Ref } from 'vue';
import {
  PostSourcePostFilterKeys,
  PostSourcePostSorts,
  type PostSourcePostFilters,
  type PostSourcePostSortType,
} from '../../contracts';

/** The query keys the source filter bar owns; every other key of the address is left alone. */
export const PostSourceFilterAddressKeys: readonly string[] = ['q', ...PostSourcePostFilterKeys, 'sort'];

/** The filter bar's state the address mirrors. */
export interface PostSourceFilterAddressState {
  readonly search: Ref<string>;
  readonly filters: Ref<PostSourcePostFilters>;
  readonly sort: Ref<PostSourcePostSortType>;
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
    [...PostSourceFilterAddressKeys]
      .sort()
      .map((key) => [key, [...textsOf(query[key])].sort()] as const)
      .filter(([, values]) => values.length > 0),
  );
}

/** The query values the state writes: the search trimmed, each chosen key, and the sort unless it is the default. */
function queryOf(state: PostSourceFilterAddressState): Record<string, string[]> {
  const query: Record<string, string[]> = {};
  const search = state.search.value.trim();
  if (search) query.q = [search];
  for (const key of PostSourcePostFilterKeys) {
    const values = state.filters.value[key] ?? [];
    if (values.length) query[key] = [...values];
  }
  if (state.sort.value !== PostSourcePostSorts[0]) query.sort = [state.sort.value];
  return query;
}

/** Takes the search, filters and sort an address's query holds; a query with none reads as none. */
function readInto(state: PostSourceFilterAddressState, query: AddressQuery): void {
  state.search.value = textsOf(query.q)[0] ?? '';
  state.filters.value = Object.fromEntries(
    PostSourcePostFilterKeys.map((key) => [key, [...new Set(textsOf(query[key]))]] as const).filter(
      ([, values]) => values.length > 0,
    ),
  );
  const sort = textsOf(query.sort)[0];
  state.sort.value = (PostSourcePostSorts as readonly string[]).includes(sort ?? '')
    ? (sort as PostSourcePostSortType)
    : PostSourcePostSorts[0]!;
}

/** The current address's query, as repeated keys. */
function windowQuery(): Record<string, string[]> {
  const params = new URLSearchParams(window.location.search);
  return Object.fromEntries([...new Set(params.keys())].map((key) => [key, params.getAll(key)]));
}

/**
 * Keeps the source filter bar in its address, Ocharo's `bindAddressFilters` model: it owns `q`, `type`, `section`,
 * `language`, `availability` and `sort` and never touches another key. On mount an address that holds any of them
 * wins (a shared link); otherwise the bar's state — a source's remembered browsing — is written to it. A choice is
 * written at once, replacing the entry so the back button does not step through each click; the address changing
 * (back, a link) is read back. Each side acts only when the other differs, so a write never reads itself back. With
 * the host's Vue Router it goes through the router; without one, through `history.replaceState` and `popstate`.
 * Leaving the page removes the owned keys, so a sibling tab does not inherit them.
 */
export function bindPostSourceFilterAddress(state: PostSourceFilterAddressState): void {
  if (typeof window === 'undefined') return;
  const router = getCurrentInstance()?.appContext.config.globalProperties.$router as AddressRouter | undefined;
  const page = router?.currentRoute.value.matched.at(-1);
  const here = () => !router || router.currentRoute.value.matched.at(-1) === page;
  const addressQuery = (): AddressQuery => (router ? router.currentRoute.value.query : windowQuery());
  let writing = 0;

  function write(owned: Record<string, string[]>) {
    const others = Object.entries(addressQuery()).filter(([key]) => !PostSourceFilterAddressKeys.includes(key));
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
    for (const key of PostSourceFilterAddressKeys) url.searchParams.delete(key);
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
