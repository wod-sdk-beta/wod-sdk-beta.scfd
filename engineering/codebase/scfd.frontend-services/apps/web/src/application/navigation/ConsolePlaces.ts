import type { RouteLocationRaw } from 'vue-router';
import {
  publisherElementId,
  type ConsolePlace,
  PipelineTab,
  ContentSourceTab,
  PlaceKind,
} from '@wod-sdk-beta/fe-scfd/admin';
import { RouteName } from './RouteName';

/** The route of each tab of a source's page. @internal */
const ContentSourceTabRoutes: Record<ContentSourceTab, RouteName> = {
  [ContentSourceTab.Overview]: RouteName.Source,
  [ContentSourceTab.Posts]: RouteName.ContentSourcePosts,
  [ContentSourceTab.Processed]: RouteName.ContentSourceProcessed,
  [ContentSourceTab.Pipelines]: RouteName.ContentSourcePipelines,
  [ContentSourceTab.Runs]: RouteName.ContentSourceRuns,
  [ContentSourceTab.Settings]: RouteName.ContentSourceSettings,
};

/** The route of each tab of a pipeline's page. @internal */
const PipelineTabRoutes: Record<PipelineTab, RouteName> = {
  [PipelineTab.Canvas]: RouteName.PipelineCanvas,
  [PipelineTab.Overview]: RouteName.PipelineOverview,
  [PipelineTab.Logs]: RouteName.PipelineLogs,
  [PipelineTab.Discoveries]: RouteName.PipelineDiscoveries,
};

/** The route of each tab of a pipeline stage's page. @internal */
const StageTabRoutes: Record<PipelineTab, RouteName> = {
  [PipelineTab.Canvas]: RouteName.PipelineStageCanvas,
  [PipelineTab.Overview]: RouteName.PipelineStageOverview,
  [PipelineTab.Logs]: RouteName.PipelineStageLogs,
  [PipelineTab.Discoveries]: RouteName.PipelineStageDiscoveries,
};

/** The query key of the runs a pipeline's canvas shows in place of the latest, once per run. */
export const CanvasRunKey = 'run';

/** Reads the route of a source tab; a tab the table does not know (a stale link) falls back to Overview. @internal */
function contentSourceTabRoute(tab: string | undefined) {
  return tab !== undefined && Object.hasOwn(ContentSourceTabRoutes, tab)
    ? ContentSourceTabRoutes[tab as ContentSourceTab]
    : ContentSourceTabRoutes[ContentSourceTab.Overview];
}

/** The route of a pipeline's place: its run, its named view, or the page that picks its own first view. @internal */
function pipelineRoute({ run, stage, tab }: Extract<ConsolePlace, { kind: typeof PlaceKind.Pipeline }>) {
  if (run) return stage ? RouteName.PipelineStageRun : RouteName.PipelineRun;
  if (tab) return (stage ? StageTabRoutes : PipelineTabRoutes)[tab];
  return stage ? RouteName.PipelineStage : RouteName.Pipeline;
}

/** Resolves a console place, as the shared panels name it, to this app's route. */
export function placeLocation(place: ConsolePlace): RouteLocationRaw {
  switch (place.kind) {
    case PlaceKind.Sources:
      return {
        name: RouteName.Sources,
        ...(place.publisher ? { hash: `#${publisherElementId(place.publisher)}` } : {}),
      };
    case PlaceKind.Available:
      return { name: RouteName.Available };
    case PlaceKind.Source:
      if (place.processed)
        return { name: RouteName.ContentSourceProcessedPost, params: { id: place.id, postId: place.processed } };
      if (place.post) return { name: RouteName.ContentSourcePost, params: { id: place.id, postId: place.post } };
      if (place.run) return { name: RouteName.ContentSourceRun, params: { id: place.id, runId: place.run } };
      return {
        name: contentSourceTabRoute(place.tab),
        params: { id: place.id },
        ...(place.tab === ContentSourceTab.Runs
          ? { query: { ...(place.day ? { day: place.day } : {}), ...(place.filter ? { filter: place.filter } : {}) } }
          : {}),
      };
    case PlaceKind.Pipeline:
      return {
        name: pipelineRoute(place),
        params: {
          id: place.id,
          ...(place.stage ? { stage: place.stage } : {}),
          ...(place.run ? { runId: place.run } : {}),
        },
        query: {
          ...(place.canvasRuns?.length ? { [CanvasRunKey]: [...place.canvasRuns] } : {}),
          ...(place.filter ? { stage: place.filter } : {}),
        },
      };
    case PlaceKind.Subject:
      return { name: RouteName.Subject, params: { id: place.id } };
    case PlaceKind.Subscribers:
      return { name: RouteName.Subscribers, query: place.section ? { section: place.section } : {} };
    default:
      return { name: place.kind };
  }
}
