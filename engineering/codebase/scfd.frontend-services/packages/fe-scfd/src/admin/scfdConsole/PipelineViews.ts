import { lazyView } from './LazyView';
import { PipelineTab } from './PipelineTab';

/** Loads the code of each view of a pipeline. */
export const PipelineViewLoaders = {
  [PipelineTab.Canvas]: () => import('./PipelineCanvas.vue'),
  [PipelineTab.Overview]: () => import('./PipelineOverview.vue'),
  [PipelineTab.Logs]: () => import('./PipelineLogs.vue'),
  [PipelineTab.Discoveries]: () => import('./PipelineDiscoveries.vue'),
};

/** Loads the code of what a canvas says of its open node. */
export const loadCanvasDetails = () => import('./PipelineCanvasInspector.vue');

export const PipelineCanvas = lazyView(PipelineViewLoaders.canvas);
export const PipelineOverview = lazyView(PipelineViewLoaders.overview);
export const PipelineLogs = lazyView(PipelineViewLoaders.logs);
export const PipelineDiscoveries = lazyView(PipelineViewLoaders.discoveries);
export const PipelineCanvasInspector = lazyView(loadCanvasDetails);
