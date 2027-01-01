import type { RouteLocationNormalizedLoaded } from 'vue-router';
import { createAppRouter, lazyPage, lazyRoute, RouterHistoryMode, type RouteConfig } from '@wod-sdk-beta/fe/router';
import { PipelineTab, ContentSourceTab } from '@wod-sdk-beta/fe-scfd/admin';
import { PipelineStageKind } from '@wod-sdk-beta/fe-scfd/contracts';
import { ShellTexts } from '../../application/texts/ShellTexts';
import { CanvasRunKey } from '../../application/navigation/ConsolePlaces';
import { RouteName } from '../../application/navigation/RouteName';
import ConsoleSession from '../ConsoleSession.vue';

/** The path segment of the pipelines page. @internal */
const PipelinesPath = 'pipelines';

/** A hash that names a content publisher. @internal */
const PublisherHash = /^#publisher-(.+)$/;

/** The publisher a `#publisher-{id}` hash names, or nothing. @internal */
function publisherOfHash(route: RouteLocationNormalizedLoaded) {
  const match = PublisherHash.exec(route.hash);
  return match ? decodeURIComponent(match[1]!) : undefined;
}

/** One source's page on a tab: its own path, its props from the route; Runs takes its `?day=` too. @internal */
function contentSourceTab(path: string, id: RouteName, title: string, tab: ContentSourceTab) {
  return {
    path,
    id,
    handle: { title },
    lazy: lazyPage(
      () => import('../../presentation/console/pages/ContentSourcePage.vue'),
      (route) => ({
        contentSourceId: String(route.params['id'] ?? ''),
        tab,
        ...(tab === ContentSourceTab.Runs && typeof route.query['day'] === 'string' ? { day: route.query['day'] } : {}),
      }),
    ),
  };
}

/** The runs an address asks the canvas for. @internal */
function canvasRunsOf(route: RouteLocationNormalizedLoaded) {
  return [route.query[CanvasRunKey]].flat().filter((id): id is string => !!id);
}

const PipelinePath = 'pipelines/:id';
const StagePath = `${PipelinePath}/stages/:stage(${Object.values(PipelineStageKind).join('|')})`;

function pipelinePage(path: string, id: RouteName, title: string, tab?: PipelineTab) {
  return {
    path,
    id,
    handle: { title },
    lazy: lazyPage(
      () => import('../../presentation/console/pages/PipelinePage.vue'),
      (route) => ({
        pipelineId: String(route.params['id'] ?? ''),
        ...(tab ? { tab } : {}),
        ...(typeof route.params['stage'] === 'string' ? { stage: route.params['stage'] as PipelineStageKind } : {}),
        ...(typeof route.params['runId'] === 'string' ? { runId: route.params['runId'] } : {}),
        canvasRuns: canvasRunsOf(route),
      }),
    ),
  };
}

/** The operator's pages and their direct links within the console layout. */
export const routes: RouteConfig = [
  {
    path: '/',
    id: RouteName.Console,
    component: ConsoleSession,
    children: [
      {
        index: true,
        id: RouteName.Home,
        handle: ShellTexts.pages.home,
        lazy: lazyRoute(() => import('../../presentation/console/pages/HomePage.vue')),
      },
      {
        path: 'sources',
        id: RouteName.Sources,
        handle: ShellTexts.pages.sources,
        lazy: lazyPage(
          () => import('../../presentation/console/pages/ContentSourcesPage.vue'),
          (route) => ({ focusPublisher: publisherOfHash(route) }),
        ),
      },
      {
        path: 'available',
        id: RouteName.Available,
        handle: ShellTexts.pages.available,
        lazy: lazyRoute(() => import('../../presentation/console/pages/AvailablePage.vue')),
      },
      contentSourceTab('sources/:id', RouteName.Source, ShellTexts.source, ContentSourceTab.Overview),
      contentSourceTab('sources/:id/posts', RouteName.ContentSourcePosts, ShellTexts.posts, ContentSourceTab.Posts),
      contentSourceTab(
        'sources/:id/processed',
        RouteName.ContentSourceProcessed,
        ShellTexts.processed,
        ContentSourceTab.Processed,
      ),
      {
        path: 'sources/:id/processed/:postId',
        id: RouteName.ContentSourceProcessedPost,
        handle: { title: ShellTexts.processedPost },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/ProcessedPostPage.vue'),
          (route) => ({
            contentSourceId: String(route.params['id'] ?? ''),
            postId: String(route.params['postId'] ?? ''),
          }),
        ),
      },
      {
        path: 'sources/:id/posts/:postId',
        id: RouteName.ContentSourcePost,
        handle: { title: ShellTexts.post },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/PostPage.vue'),
          (route) => ({
            contentSourceId: String(route.params['id'] ?? ''),
            postId: String(route.params['postId'] ?? ''),
          }),
        ),
      },
      contentSourceTab('sources/:id/runs', RouteName.ContentSourceRuns, ShellTexts.runs, ContentSourceTab.Runs),
      contentSourceTab(
        'sources/:id/pipelines',
        RouteName.ContentSourcePipelines,
        ShellTexts.pipelines,
        ContentSourceTab.Pipelines,
      ),
      {
        path: 'sources/:id/pipelines/:runId',
        id: RouteName.ContentSourceRun,
        handle: { title: ShellTexts.runAudit },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/RunPage.vue'),
          (route) => ({
            contentSourceId: String(route.params['id'] ?? ''),
            runId: String(route.params['runId'] ?? ''),
          }),
        ),
      },
      contentSourceTab(
        'sources/:id/settings',
        RouteName.ContentSourceSettings,
        ShellTexts.settings,
        ContentSourceTab.Settings,
      ),
      {
        path: PipelinesPath,
        id: RouteName.Pipelines,
        handle: ShellTexts.pages.pipelines,
        lazy: lazyRoute(() => import('../../presentation/console/pages/PipelinesPage.vue')),
      },
      pipelinePage(PipelinePath, RouteName.Pipeline, ShellTexts.pipeline),
      pipelinePage(`${PipelinePath}/canvas`, RouteName.PipelineCanvas, ShellTexts.canvas, PipelineTab.Canvas),
      pipelinePage(`${PipelinePath}/overview`, RouteName.PipelineOverview, ShellTexts.overview, PipelineTab.Overview),
      pipelinePage(`${PipelinePath}/logs`, RouteName.PipelineLogs, ShellTexts.logs, PipelineTab.Logs),
      pipelinePage(
        `${PipelinePath}/discoveries`,
        RouteName.PipelineDiscoveries,
        ShellTexts.discoveries,
        PipelineTab.Discoveries,
      ),
      pipelinePage(`${PipelinePath}/runs/:runId`, RouteName.PipelineRun, ShellTexts.runAudit, PipelineTab.Logs),
      pipelinePage(StagePath, RouteName.PipelineStage, ShellTexts.stage),
      pipelinePage(`${StagePath}/canvas`, RouteName.PipelineStageCanvas, ShellTexts.canvas, PipelineTab.Canvas),
      pipelinePage(`${StagePath}/overview`, RouteName.PipelineStageOverview, ShellTexts.overview, PipelineTab.Overview),
      pipelinePage(`${StagePath}/logs`, RouteName.PipelineStageLogs, ShellTexts.logs, PipelineTab.Logs),
      pipelinePage(
        `${StagePath}/discoveries`,
        RouteName.PipelineStageDiscoveries,
        ShellTexts.discoveries,
        PipelineTab.Discoveries,
      ),
      pipelinePage(`${StagePath}/runs/:runId`, RouteName.PipelineStageRun, ShellTexts.runAudit, PipelineTab.Logs),
      {
        path: 'runs/:runId',
        id: RouteName.Run,
        handle: { title: ShellTexts.runAudit },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/RunAddressPage.vue'),
          (route) => ({ runId: String(route.params['runId'] ?? '') }),
        ),
      },
      {
        path: 'subjects',
        id: RouteName.Subjects,
        handle: ShellTexts.pages.subjects,
        lazy: lazyRoute(() => import('../../presentation/console/pages/SubjectsPage.vue')),
      },
      {
        path: 'subjects/:id',
        id: RouteName.Subject,
        handle: { title: ShellTexts.subject },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/SubjectPage.vue'),
          (route) => ({ subjectId: String(route.params['id'] ?? '') }),
        ),
      },
      {
        path: 'subscribers',
        id: RouteName.Subscribers,
        handle: ShellTexts.pages.subscribers,
        lazy: lazyPage(
          () => import('../../presentation/console/pages/SubscribersPage.vue'),
          (route) => ({ section: typeof route.query['section'] === 'string' ? route.query['section'] : undefined }),
        ),
      },
      {
        path: 'access',
        id: RouteName.Access,
        handle: ShellTexts.pages.access,
        lazy: lazyRoute(() => import('../../presentation/console/pages/AccessPage.vue')),
      },
      {
        path: 'settings/media',
        id: RouteName.Media,
        handle: ShellTexts.pages.media,
        lazy: lazyRoute(() => import('../../presentation/console/pages/MediaPage.vue')),
      },
    ],
  },
];

/** Creates the app's router over `history`: the browser's in the app, memory in tests. */
export function createWebRouter(history: RouterHistoryMode = RouterHistoryMode.Browser) {
  return createAppRouter(routes, { titleSuffix: 'SCFD', routePersistence: false, history });
}
