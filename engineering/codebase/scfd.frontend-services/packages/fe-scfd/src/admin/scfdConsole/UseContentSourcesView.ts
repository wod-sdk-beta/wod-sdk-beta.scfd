import { computed, reactive } from 'vue';
import type { ScfdConsole } from './ScfdConsole';
import { ContentSourcesFilter } from './ContentSourcesFilter';

interface ContentSourcesView {
  search: string;
  filter: ContentSourcesFilter;
  activeOnly: boolean;
  collapsed: Set<string>;
  scrollTop: number;
}

/** The addressable Sources filters, collapsed publishers and vertical position. */
export interface ContentSourcesGalleryState {
  readonly search: string;
  readonly filter: string;
  readonly activeOnly: boolean;
  readonly collapsed: readonly string[];
  readonly scrollTop: number;
}

const views = new WeakMap<ScfdConsole, WeakMap<object, ContentSourcesView>>();

/** Remembers one Sources view per connected session while browsing its detail pages. */
export function useContentSourcesView(session: ScfdConsole) {
  const state = computed(() => {
    const client = session.client.value;
    let clients = views.get(session);
    if (!clients) views.set(session, (clients = new WeakMap()));
    const key = client ?? session;
    let saved = clients.get(key);
    if (!saved) {
      saved = reactive({
        search: '',
        filter: ContentSourcesFilter.All,
        activeOnly: true,
        collapsed: new Set<string>(),
        scrollTop: 0,
      });
      clients.set(key, saved);
    }
    return saved;
  });
  return state;
}
