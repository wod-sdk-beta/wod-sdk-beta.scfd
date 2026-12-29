import type { RouteLocationNormalizedLoaded } from 'vue-router';
import { createAppRouter, lazyPage, lazyRoute, RouterHistoryMode, type RouteConfig } from '@wod-sdk-beta/fe/router';
import { PipelineTab, ContentSourceTab } from '@wod-sdk-beta/fe-scfd/admin';
import { PipelineStageKind } from '@wod-sdk-beta/fe-scfd/contracts';
import { shellTexts } from '../../application/language/ShellLanguage';
import type { ShellPage, ShellTitle } from '../../application/language/texts/EnglishShell';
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

/** The app's name, which ends every document title. */
export const AppTitle = 'SCFD';

/** The document title of a place, as the router writes it when the place opens. */
export function documentTitleOf(route: RouteLocationNormalizedLoaded) {
  const { title } = route.meta as { readonly title?: () => string };
  return title ? `${title()} · ${AppTitle}` : AppTitle;
}

/** A page's title and description, read at each use so they follow the language. @internal */
const pageHandle = (page: ShellPage) => ({
  title: () => shellTexts().pages[page].title,
  description: () => shellTexts().pages[page].description,
});

/** The title of a page inside a source, a pipeline or a subject. @internal */
const titleHandle = (title: ShellTitle) => ({ title: () => shellTexts()[title] });

/** One source's page on a tab: its own path, its props from the route; Runs takes its `?day=` too. @internal */
function contentSourceTab(path: string, id: RouteName, handle: { title: () => string }, tab: ContentSourceTab) {
  return {
    path,
    id,
    handle,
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

function pipelinePage(path: string, id: RouteName, handle: { title: () => string }, tab?: PipelineTab) {
  return {
    path,
    id,
    handle,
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
        handle: pageHandle('home'),
        lazy: lazyRoute(() => import('../../presentation/console/pages/HomePage.vue')),
      },
      {
        path: 'sources',
        id: RouteName.Sources,
        handle: pageHandle('sources'),
        lazy: lazyPage(
          () => import('../../presentation/console/pages/ContentSourcesPage.vue'),
          (route) => ({ focusPublisher: publisherOfHash(route) }),
        ),
      },
      {
        path: 'available',
        id: RouteName.Available,
        handle: pageHandle('available'),
        lazy: lazyRoute(() => import('../../presentation/console/pages/AvailablePage.vue')),
      },
      contentSourceTab('sources/:id', RouteName.Source, titleHandle('source'), ContentSourceTab.Overview),
      contentSourceTab('sources/:id/posts', RouteName.ContentSourcePosts, titleHandle('posts'), ContentSourceTab.Posts),
      contentSourceTab(
        'sources/:id/processed',
        RouteName.ContentSourceProcessed,
        titleHandle('processed'),
        ContentSourceTab.Processed,
      ),
      {
        path: 'sources/:id/processed/:postId',
        id: RouteName.ContentSourceProcessedPost,
        handle: titleHandle('processedPost'),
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
        handle: titleHandle('post'),
        lazy: lazyPage(
          () => import('../../presentation/console/pages/PostPage.vue'),
          (route) => ({
            contentSourceId: String(route.params['id'] ?? ''),
            postId: String(route.params['postId'] ?? ''),
          }),
        ),
      },
      contentSourceTab('sources/:id/runs', RouteName.ContentSourceRuns, titleHandle('runs'), ContentSourceTab.Runs),
      contentSourceTab(
        'sources/:id/pipelines',
        RouteName.ContentSourcePipelines,
        titleHandle('pipelines'),
        ContentSourceTab.Pipelines,
      ),
      {
        path: 'sources/:id/pipelines/:runId',
        id: RouteName.ContentSourceRun,
        handle: titleHandle('runAudit'),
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
        titleHandle('settings'),
        ContentSourceTab.Settings,
      ),
      {
        path: PipelinesPath,
        id: RouteName.Pipelines,
        handle: pageHandle('pipelines'),
        lazy: lazyRoute(() => import('../../presentation/console/pages/PipelinesPage.vue')),
      },
      pipelinePage(PipelinePath, RouteName.Pipeline, titleHandle('pipeline')),
      pipelinePage(`${PipelinePath}/canvas`, RouteName.PipelineCanvas, titleHandle('canvas'), PipelineTab.Canvas),
      pipelinePage(
        `${PipelinePath}/overview`,
        RouteName.PipelineOverview,
        titleHandle('overview'),
        PipelineTab.Overview,
      ),
      pipelinePage(`${PipelinePath}/logs`, RouteName.PipelineLogs, titleHandle('logs'), PipelineTab.Logs),
      pipelinePage(
        `${PipelinePath}/discoveries`,
        RouteName.PipelineDiscoveries,
        titleHandle('discoveries'),
        PipelineTab.Discoveries,
      ),
      pipelinePage(`${PipelinePath}/runs/:runId`, RouteName.PipelineRun, titleHandle('runAudit'), PipelineTab.Logs),
      pipelinePage(StagePath, RouteName.PipelineStage, titleHandle('stage')),
      pipelinePage(`${StagePath}/canvas`, RouteName.PipelineStageCanvas, titleHandle('canvas'), PipelineTab.Canvas),
      pipelinePage(
        `${StagePath}/overview`,
        RouteName.PipelineStageOverview,
        titleHandle('overview'),
        PipelineTab.Overview,
      ),
      pipelinePage(`${StagePath}/logs`, RouteName.PipelineStageLogs, titleHandle('logs'), PipelineTab.Logs),
      pipelinePage(
        `${StagePath}/discoveries`,
        RouteName.PipelineStageDiscoveries,
        titleHandle('discoveries'),
        PipelineTab.Discoveries,
      ),
      pipelinePage(`${StagePath}/runs/:runId`, RouteName.PipelineStageRun, titleHandle('runAudit'), PipelineTab.Logs),
      {
        path: 'runs/:runId',
        id: RouteName.Run,
        handle: titleHandle('runAudit'),
        lazy: lazyPage(
          () => import('../../presentation/console/pages/RunAddressPage.vue'),
          (route) => ({ runId: String(route.params['runId'] ?? '') }),
        ),
      },
      {
        path: 'subjects',
        id: RouteName.Subjects,
        handle: pageHandle('subjects'),
        lazy: lazyRoute(() => import('../../presentation/console/pages/SubjectsPage.vue')),
      },
      {
        path: 'subjects/:id',
        id: RouteName.Subject,
        handle: titleHandle('subject'),
        lazy: lazyPage(
          () => import('../../presentation/console/pages/SubjectPage.vue'),
          (route) => ({ subjectId: String(route.params['id'] ?? '') }),
        ),
      },
      {
        path: 'subscribers',
        id: RouteName.Subscribers,
        handle: pageHandle('subscribers'),
        lazy: lazyPage(
          () => import('../../presentation/console/pages/SubscribersPage.vue'),
          (route) => ({ section: typeof route.query['section'] === 'string' ? route.query['section'] : undefined }),
        ),
      },
      {
        path: 'access',
        id: RouteName.Access,
        handle: pageHandle('access'),
        lazy: lazyRoute(() => import('../../presentation/console/pages/AccessPage.vue')),
      },
      {
        path: 'settings/media',
        id: RouteName.Media,
        handle: pageHandle('media'),
        lazy: lazyRoute(() => import('../../presentation/console/pages/MediaPage.vue')),
      },
    ],
  },
];

/** Creates the app's router over `history`: the browser's in the app, memory in tests. */
export function createWebRouter(history: RouterHistoryMode = RouterHistoryMode.Browser) {
  return createAppRouter(routes, { titleSuffix: AppTitle, routePersistence: false, history });
}
