import type { RouteLocationRaw } from 'vue-router';
import { publisherElementId, type ConsolePlace, PipelineTab, SourceTab, PlaceKind } from '@wow-two-beta/fe-scfd/admin';
import { RouteName } from './RouteName';

/** The route of each tab of a source's page. @internal */
const SourceTabRoutes: Record<SourceTab, RouteName> = {
  [SourceTab.Overview]: RouteName.Source,
  [SourceTab.Posts]: RouteName.SourcePosts,
  [SourceTab.Processed]: RouteName.SourceProcessed,
  [SourceTab.Pipelines]: RouteName.SourcePipelines,
  [SourceTab.Runs]: RouteName.SourceRuns,
  [SourceTab.Settings]: RouteName.SourceSettings,
};

/** The route of each tab of a pipeline's page. @internal */
const PipelineTabRoutes: Record<PipelineTab, RouteName> = {
  [PipelineTab.Overview]: RouteName.Pipeline,
  [PipelineTab.Logs]: RouteName.PipelineLogs,
  [PipelineTab.Discoveries]: RouteName.PipelineDiscoveries,
};

/** The route of each tab of a pipeline stage's page. @internal */
const StageTabRoutes: Record<PipelineTab, RouteName> = {
  [PipelineTab.Overview]: RouteName.PipelineStage,
  [PipelineTab.Logs]: RouteName.PipelineStageLogs,
  [PipelineTab.Discoveries]: RouteName.PipelineStageDiscoveries,
};

/** Reads the route of a source tab; a tab the table does not know (a stale link) falls back to Overview. @internal */
function sourceTabRoute(tab: string | undefined) {
  return tab !== undefined && Object.hasOwn(SourceTabRoutes, tab)
    ? SourceTabRoutes[tab as SourceTab]
    : SourceTabRoutes[SourceTab.Overview];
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
        return { name: RouteName.SourceProcessedPost, params: { id: place.id, postId: place.processed } };
      if (place.post) return { name: RouteName.SourcePost, params: { id: place.id, postId: place.post } };
      if (place.run) return { name: RouteName.SourceRun, params: { id: place.id, runId: place.run } };
      return {
        name: sourceTabRoute(place.tab),
        params: { id: place.id },
        ...(place.tab === SourceTab.Runs && place.day ? { query: { day: place.day } } : {}),
      };
    case PlaceKind.Pipeline:
      return {
        name: place.run
          ? place.stage
            ? RouteName.PipelineStageRun
            : RouteName.PipelineRun
          : (place.stage ? StageTabRoutes : PipelineTabRoutes)[place.tab ?? PipelineTab.Overview],
        params: {
          id: place.id,
          ...(place.stage ? { stage: place.stage } : {}),
          ...(place.run ? { runId: place.run } : {}),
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
