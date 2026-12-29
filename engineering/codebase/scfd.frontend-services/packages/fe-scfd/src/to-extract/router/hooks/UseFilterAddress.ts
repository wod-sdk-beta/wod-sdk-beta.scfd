import { onBeforeUnmount, onScopeDispose, shallowRef, watch, type Ref } from 'vue';

/** An address's query as repeated keys; a key without a value is left out. */
export type AddressQuery = Readonly<Record<string, readonly string[]>>;

/** The query values a page's filters write; a key left out, empty or undefined holds nothing. */
export type FilterQuery = Readonly<Record<string, string | readonly string[] | undefined>>;

/** A page's filters, as its address holds them. */
export interface FilterAddress {
  /** The query keys the filters own; every other key of the address is left alone. */
  readonly keys: readonly string[];
  /** The filters as query values; one at its default is left out, so a plain address means no filter. */
  write(): FilterQuery;
  /** Takes the filters an address holds; a key it does not hold means the default. */
  read(query: AddressQuery): void;
  /** Whether the open address is the filters' own; while false they neither follow nor write it. Always, by default. */
  active?(): boolean;
  /** Runs after an address brought other filters, by Back or a link; never for the first read. */
  followed?(): void;
}

/** The part of Vue Router the filters use. */
export interface AddressRouter {
  readonly currentRoute: Readonly<
    Ref<{
      readonly query: Readonly<Record<string, unknown>>;
      readonly hash?: string;
      readonly matched: readonly unknown[];
    }>
  >;
  replace(to: { query: Record<string, string | null | (string | null)[]>; hash?: string }): Promise<unknown>;
}

/** Configures where the filters are kept. */
export interface FilterAddressOptions {
  /** The app's router; without one the filters sit in the window's own address. */
  readonly router?: AddressRouter;
  /** Whether the keys leave the address when the filters go but their page stays, like a tab. Default `false`. */
  readonly isClearedOnLeave?: boolean;
}

/** An address the filters are kept in. */
interface AddressBar {
  /** Reads the query; reactive, so a watcher runs again once the address moves. */
  read(): AddressQuery;
  /** Whether the page the filters opened on is the one shown. */
  isHere(): boolean;
  /** Puts `owned` in place of what the filters' keys hold, adding no step to the history. */
  replace(owned: FilterQuery): Promise<unknown> | void;
}

/** The query's non-empty values, whether a key holds one value, repeats or stands bare. */
function queryOf(raw: Readonly<Record<string, unknown>>): AddressQuery {
  return Object.fromEntries(
    Object.entries(raw)
      .map(([key, value]) => {
        const values = Array.isArray(value) ? value : [value];
        return [key, values.filter((part): part is string => typeof part === 'string' && part !== '')] as const;
      })
      .filter(([, values]) => values.length > 0),
  );
}

function routerBar(router: AddressRouter, keys: readonly string[]): AddressBar {
  const { currentRoute } = router;
  const page = currentRoute.value.matched.at(-1);
  return {
    read: () => queryOf(currentRoute.value.query),
    isHere: () => currentRoute.value.matched.at(-1) === page,
    replace(owned) {
      const { query, hash } = currentRoute.value;
      const others = Object.entries(query).filter(([key]) => !keys.includes(key)) as [string, string | null][];
      const written = Object.entries(owned).flatMap(([key, value]) =>
        value?.length ? [[key, typeof value === 'string' ? value : [...value]] as const] : [],
      );
      return router.replace({ query: Object.fromEntries([...others, ...written]), ...(hash ? { hash } : {}) });
    },
  };
}

function windowBar(keys: readonly string[]): AddressBar {
  /** Counts the address's moves, which the window tells of but does not hold as state. */
  const moves = shallowRef(0);
  const onMove = () => (moves.value += 1);
  window.addEventListener('popstate', onMove);
  onScopeDispose(() => window.removeEventListener('popstate', onMove));
  return {
    read() {
      void moves.value;
      const params = new URLSearchParams(window.location.search);
      return queryOf(Object.fromEntries([...new Set(params.keys())].map((key) => [key, params.getAll(key)])));
    },
    isHere: () => true,
    replace(owned) {
      const url = new URL(window.location.href);
      for (const key of keys) url.searchParams.delete(key);
      for (const [key, values] of Object.entries(queryOf(owned)))
        for (const value of values) url.searchParams.append(key, value);
      window.history.replaceState(window.history.state, '', url);
      onMove();
    },
  };
}

/** Keeps a page's filters and its address in step, so a reload, Back and a shared link keep them; call it in setup. */
export function useFilterAddress(filters: FilterAddress, options: FilterAddressOptions = {}): void {
  if (typeof window === 'undefined') return;
  const { keys } = filters;
  const bar = options.router ? routerBar(options.router, keys) : windowBar(keys);
  /** The owned keys' values as one text to compare, in any order. */
  const comparable = (query: AddressQuery) =>
    JSON.stringify(
      [...keys]
        .sort()
        .map((key) => [key, [...(query[key] ?? [])].sort()] as const)
        .filter(([, values]) => values.length > 0),
    );
  const isHere = () => bar.isHere() && (filters.active?.() ?? true);
  const held = () => comparable(queryOf(filters.write()));
  const addressed = () => comparable(bar.read());
  const nothing = comparable({});
  let writing = 0;
  /** The address the filters were last in place on. */
  let last = addressed();

  function write(owned = filters.write()) {
    writing += 1;
    void Promise.resolve(bar.replace(owned)).finally(() => {
      writing -= 1;
    });
  }

  if (last !== nothing) filters.read(bar.read());
  else if (isHere() && held() !== nothing) write();

  watch(held, () => {
    if (isHere() && addressed() !== held()) write();
  });
  watch([addressed, isHere], ([address, isShown], [, wasShown]) => {
    if (!isShown) return;
    const left = last;
    last = address;
    if (writing > 0 || address === held()) return;
    // Back on an entry left before the filters reached it, or on one that names none: it takes the filters held.
    if (!wasShown && (address === left || address === nothing)) return write();
    filters.read(bar.read());
    filters.followed?.();
  });
  onBeforeUnmount(() => {
    if (options.isClearedOnLeave && isHere() && addressed() !== nothing) write({});
  });
}

/** One filter that holds a single text. */
export interface TextFilter {
  readonly state: Ref<string>;
  /** The text that means the filter is not set. */
  readonly unset: string;
  /** Every value it takes; an address with another reads as not set. Left out, any text is taken. */
  readonly choices?: readonly string[];
}

/** Keeps single-text filters in the address, each under its key. */
export function useTextFilterAddress(
  filters: Readonly<Record<string, TextFilter>>,
  options: FilterAddressOptions = {},
): void {
  const entries = Object.entries(filters);
  useFilterAddress(
    {
      keys: Object.keys(filters),
      write: () =>
        Object.fromEntries(
          entries
            .map(([key, { state, unset }]) => [key, state.value.trim(), unset] as const)
            .filter(([, value, unset]) => value !== unset)
            .map(([key, value]) => [key, value]),
        ),
      read(query) {
        for (const [key, { state, unset, choices }] of entries) {
          const value = query[key]?.[0]?.trim() || unset;
          state.value = !choices || choices.includes(value) ? value : unset;
        }
      },
    },
    options,
  );
}
