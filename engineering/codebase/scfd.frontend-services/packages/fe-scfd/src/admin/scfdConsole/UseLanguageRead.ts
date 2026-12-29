import { onScopeDispose, watch } from 'vue';
import {
  LoadMoreState,
  type LoadMore,
  type LoadMoreSource,
  type PageSizeBounds,
} from '@wod-sdk-beta/fe/foundation/virtualization';
import { consoleLanguage } from './ConsoleLanguage';

/** Reads a view's answers again once another language shows; the view keeps the old ones until the new ones land. */
export function useLanguageRead(read: () => unknown): void {
  watch(consoleLanguage, () => void read());
}

/** Reads the loaded items of a long list again in the next language, in place, so the reader's position stays. */
export function useLanguageListRead<TItem, TCursor, TMeta, TFailure>(
  loader: LoadMore<TItem, TCursor, TMeta>,
  source: LoadMoreSource<TItem, TCursor, TMeta, TFailure>,
  key: (item: TItem) => string,
  pageSizes: () => PageSizeBounds,
): { readAgain: () => Promise<void> } {
  let reading: AbortController | undefined;

  async function readAgain() {
    reading?.abort();
    if (loader.state.value === LoadMoreState.Unavailable) return loader.refresh();
    const { signal } = (reading = new AbortController());
    const { minimum, maximum } = pageSizes();
    const old = new Set(loader.items.value.map(key));
    // The head read brings the counts and one page.
    await loader.refreshHead();
    // Items may have left the list, so the pages stop where the loaded ones ended.
    let rest = old.size > minimum ? old.size + maximum : 0;
    let cursor: TCursor | null = null;
    while (rest > 0 && old.size && !signal.aborted) {
      const page = await source.read({ cursor, limit: maximum, signal });
      if (signal.aborted || !page.ok) return;
      const shown = new Set(loader.items.value.map(key));
      for (const item of page.value.items) if (old.delete(key(item)) && shown.has(key(item))) loader.upsert(item);
      rest -= page.value.items.length;
      cursor = page.value.next;
      if (cursor === null || !page.value.items.length) return;
    }
  }

  useLanguageRead(readAgain);
  onScopeDispose(() => reading?.abort());
  return { readAgain };
}
