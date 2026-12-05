import { computed, reactive } from 'vue';
import type { ScfdConsole } from './ScfdConsole';
import { SourcesFilter } from './SourcesFilter';

interface SourcesView {
  search: string;
  filter: SourcesFilter;
  activeOnly: boolean;
  collapsed: Set<string>;
  scrollTop: number;
}

/** The addressable Sources filters, collapsed publishers and vertical position. */
export interface SourcesGalleryState {
  readonly search: string;
  readonly filter: string;
  readonly activeOnly: boolean;
  readonly collapsed: readonly string[];
  readonly scrollTop: number;
}

const views = new WeakMap<ScfdConsole, WeakMap<object, SourcesView>>();

/** Remembers one Sources view per connected session while browsing its detail pages. */
export function useSourcesView(session: ScfdConsole) {
  const state = computed(() => {
    const client = session.client.value;
    let clients = views.get(session);
    if (!clients) views.set(session, (clients = new WeakMap()));
    const key = client ?? session;
    let saved = clients.get(key);
    if (!saved) {
      saved = reactive({
        search: '',
        filter: SourcesFilter.All,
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
