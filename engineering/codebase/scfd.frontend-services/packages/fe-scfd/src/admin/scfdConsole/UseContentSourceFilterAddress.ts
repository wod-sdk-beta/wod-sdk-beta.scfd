import type { Ref } from 'vue';
import {
  ContentSourcePostFilterKeys,
  ContentSourcePostSorts,
  type ContentSourcePostFilters,
  type ContentSourcePostSortType,
} from '../../contracts';
import { useFilterAddress, type FilterAddress } from '../../to-extract/router/hooks/UseFilterAddress';
import { useConsoleAddress } from './UseConsoleAddress';

/** The filter bar's state the address mirrors. */
export interface ContentSourceFilterAddressState {
  readonly search: Ref<string>;
  readonly filters: Ref<ContentSourcePostFilters>;
  readonly sort: Ref<ContentSourcePostSortType>;
}

/** Keeps the source filter bar in its address, owning `q`, `type`, `section`, `language`, `availability` and `sort`. */
export function bindContentSourceFilterAddress({ search, filters, sort }: ContentSourceFilterAddressState): void {
  const address: FilterAddress = {
    keys: ['q', ...ContentSourcePostFilterKeys, 'sort'],
    write() {
      const query: Record<string, string | readonly string[]> = {};
      const text = search.value.trim();
      if (text) query.q = text;
      for (const key of ContentSourcePostFilterKeys) {
        const values = filters.value[key] ?? [];
        if (values.length) query[key] = values;
      }
      if (sort.value !== ContentSourcePostSorts[0]) query.sort = sort.value;
      return query;
    },
    read(query) {
      search.value = query.q?.[0] ?? '';
      filters.value = Object.fromEntries(
        ContentSourcePostFilterKeys.map((key) => [key, [...new Set(query[key] ?? [])]] as const).filter(
          ([, values]) => values.length > 0,
        ),
      );
      sort.value = ContentSourcePostSorts.find((item) => item === query.sort?.[0]) ?? ContentSourcePostSorts[0]!;
    },
  };
  useFilterAddress(address, useConsoleAddress());
}
