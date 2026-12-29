import { ContentSourceTab } from './ContentSourceTab';
import { lazyView } from './LazyView';

/** Loads the code of each tab of a source. */
export const ContentSourceViewLoaders = {
  [ContentSourceTab.Overview]: () => import('./ContentSourceOverviewTab.vue'),
  [ContentSourceTab.Posts]: () => import('./ContentSourcePostsTab.vue'),
  [ContentSourceTab.Processed]: () => import('./ContentSourceProcessedTab.vue'),
  [ContentSourceTab.Pipelines]: () => import('./ContentSourcePipelinesTab.vue'),
  [ContentSourceTab.Runs]: () => import('./ContentSourceRunsTab.vue'),
  [ContentSourceTab.Settings]: () => import('./ContentSourceSettingsTab.vue'),
};

export const ContentSourceOverviewTab = lazyView(ContentSourceViewLoaders.overview);
export const ContentSourcePostsTab = lazyView(ContentSourceViewLoaders.posts);
export const ContentSourceProcessedTab = lazyView(ContentSourceViewLoaders.processed);
export const ContentSourcePipelinesTab = lazyView(ContentSourceViewLoaders.pipelines);
export const ContentSourceRunsTab = lazyView(ContentSourceViewLoaders.runs);
export const ContentSourceSettingsTab = lazyView(ContentSourceViewLoaders.settings);
