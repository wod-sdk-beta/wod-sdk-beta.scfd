import { inject, onBeforeUnmount, onMounted, watch, type InjectionKey, type Ref } from 'vue';

/** An address's query as repeated keys; a key without a value is left out. */
export type FilterAddressQuery = Readonly<Record<string, readonly string[]>>;

/** A page's filters, as its address holds them. */
export interface FilterAddress {
  /** The query keys the filters own; every other key of the address is left alone. */
  readonly keys: readonly string[];
  /** The filters as query values; one at its default is left out, so a plain address means no filter. */
  write(): FilterAddressQuery;
  /** Takes the filters an address holds; a key it does not hold means the default. */
  read(query: FilterAddressQuery): void;
}

/** The part of a host's Vue Router the filters use, so this package depends on no router. */
export interface ConsoleRouter {
  readonly currentRoute: Readonly<
    Ref<{
      readonly query: Readonly<Record<string, unknown>>;
      readonly hash?: string;
      readonly matched: readonly unknown[];
    }>
  >;
  replace(to: { query: Record<string, string | string[]>; hash?: string }): Promise<unknown>;
}

/** Carries the host's router from the console session to the panels that keep filters in the address. @internal */
export const ConsoleRouterKey: InjectionKey<ConsoleRouter | undefined> = Symbol('scfd.router');

/** The query's non-empty values, whether a key holds one value, repeats or stands bare. */
function queryOf(raw: Readonly<Record<string, unknown>>): FilterAddressQuery {
  return Object.fromEntries(
    Object.entries(raw)
      .map(([key, value]) => {
        const values = Array.isArray(value) ? value : [value];
        return [key, values.filter((part): part is string => typeof part === 'string' && part !== '')] as const;
      })
      .filter(([, values]) => values.length > 0),
  );
}

/** The current address's query, as repeated keys. */
function windowQuery(): FilterAddressQuery {
  const params = new URLSearchParams(window.location.search);
  return queryOf(Object.fromEntries([...new Set(params.keys())].map((key) => [key, params.getAll(key)])));
}

/** Keeps a page's filters in its address, so a reload, Back and a shared link keep them. */
export function bindFilterAddress(address: FilterAddress): void {
  if (typeof window === 'undefined') return;
  const router = inject(ConsoleRouterKey, undefined);
  const page = router?.currentRoute.value.matched.at(-1);
  const here = () => !router || router.currentRoute.value.matched.at(-1) === page;
  const addressQuery = () => (router ? queryOf(router.currentRoute.value.query) : windowQuery());
  /** The owned keys' values as one text to compare, in any order. */
  const comparable = (query: FilterAddressQuery) =>
    JSON.stringify(
      [...address.keys]
        .sort()
        .map((key) => [key, [...(query[key] ?? [])].sort()] as const)
        .filter(([, values]) => values.length > 0),
    );
  let writing = 0;

  function write(owned: FilterAddressQuery) {
    if (router) {
      const others = Object.entries(addressQuery()).filter(([key]) => !address.keys.includes(key));
      const query = Object.fromEntries(
        [...others, ...Object.entries(owned)].map(([key, values]) => [
          key,
          values.length === 1 ? values[0]! : [...values],
        ]),
      );
      writing += 1;
      const hash = router.currentRoute.value.hash;
      void router.replace({ query, ...(hash ? { hash } : {}) }).finally(() => {
        writing -= 1;
      });
      return;
    }
    const url = new URL(window.location.href);
    for (const key of address.keys) url.searchParams.delete(key);
    for (const [key, values] of Object.entries(owned)) for (const value of values) url.searchParams.append(key, value);
    window.history.replaceState(window.history.state, '', url);
  }

  const held = () => comparable(address.write());
  const addressed = () => comparable(addressQuery());
  if (addressed() !== comparable({})) address.read(addressQuery());
  else if (held() !== addressed()) write(address.write());

  watch(held, () => {
    if (here() && addressed() !== held()) write(address.write());
  });
  function follow() {
    if (here() && writing === 0 && addressed() !== held()) address.read(addressQuery());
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

/** One filter that holds a single text. */
interface TextFilter {
  readonly state: Ref<string>;
  /** The text that means the filter is not set. */
  readonly unset: string;
  /** Every value it takes; an address with another reads as not set. Left out, any text is taken. */
  readonly choices?: readonly string[];
}

/** Keeps single-text filters in the address, each under its key. */
export function bindTextFilterAddress(filters: Readonly<Record<string, TextFilter>>): void {
  const entries = Object.entries(filters);
  bindFilterAddress({
    keys: Object.keys(filters),
    write: () =>
      Object.fromEntries(
        entries
          .map(([key, { state, unset }]) => [key, state.value.trim(), unset] as const)
          .filter(([, value, unset]) => value !== '' && value !== unset)
          .map(([key, value]) => [key, [value]]),
      ),
    read: (query) => {
      for (const [key, { state, unset, choices }] of entries) {
        const value = query[key]?.[0] ?? unset;
        state.value = !choices || choices.includes(value) ? value : unset;
      }
    },
  });
}
