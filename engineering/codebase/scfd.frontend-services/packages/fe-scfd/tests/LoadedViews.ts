import { ContentSourceViewLoaders } from '../src/admin/scfdConsole/ContentSourceViews';
import { loadCanvasDetails, PipelineViewLoaders } from '../src/admin/scfdConsole/PipelineViews';

/** Loads the code of every source and pipeline tab and the canvas details, so a mounted page shows them at once. */
export async function loadViews() {
  const loaders = [
    ...Object.values(ContentSourceViewLoaders),
    ...Object.values(PipelineViewLoaders),
    loadCanvasDetails,
  ];
  await Promise.all(loaders.map((load) => load()));
}
