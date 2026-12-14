import type { RouteLocationNormalizedLoaded } from 'vue-router';
import { createAppRouter, lazyPage, lazyRoute, RouterHistoryMode, type RouteConfig } from '@wod-sdk-beta/fe/router';
import { PipelineTab, ContentSourceTab } from '@wod-sdk-beta/fe-scfd/admin';
import { PipelineStageKind } from '@wod-sdk-beta/fe-scfd/contracts';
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

/** The pages iteration 1 removed; their old addresses open Sources. @internal */
const RemovedPages = ['runs', 'posts', 'subscriptions', 'hosts'];

const PipelinePath = 'pipelines/:id';
const StagePath = `${PipelinePath}/stages/:stage(${Object.values(PipelineStageKind).join('|')})`;

function pipelinePage(path: string, id: RouteName, title: string, tab: PipelineTab = PipelineTab.Overview) {
  return {
    path,
    id,
    handle: { title },
    lazy: lazyPage(
      () => import('../../presentation/console/pages/PipelinePage.vue'),
      (route) => ({
        pipelineId: String(route.params['id'] ?? ''),
        tab,
        ...(typeof route.params['stage'] === 'string' ? { stage: route.params['stage'] as PipelineStageKind } : {}),
        ...(typeof route.params['runId'] === 'string' ? { runId: route.params['runId'] } : {}),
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
        handle: { title: 'Home', description: 'How the open workspace is doing: collections, failures and delivery.' },
        lazy: lazyRoute(() => import('../../presentation/console/pages/HomePage.vue')),
      },
      {
        path: 'sources',
        id: RouteName.Sources,
        handle: {
          title: 'Content sources',
          description: 'The sources we can read, by publisher. Open one for its sections and posts.',
        },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/ContentSourcesPage.vue'),
          (route) => ({ focusPublisher: publisherOfHash(route) }),
        ),
      },
      {
        path: 'available',
        id: RouteName.Available,
        handle: {
          title: 'Available',
          description: 'Turn on a registered source to start collecting it on this instance.',
        },
        lazy: lazyRoute(() => import('../../presentation/console/pages/AvailablePage.vue')),
      },
      contentSourceTab('sources/:id', RouteName.Source, 'Source', ContentSourceTab.Overview),
      contentSourceTab('sources/:id/posts', RouteName.ContentSourcePosts, 'Posts', ContentSourceTab.Posts),
      contentSourceTab(
        'sources/:id/processed',
        RouteName.ContentSourceProcessed,
        'Processed',
        ContentSourceTab.Processed,
      ),
      {
        path: 'sources/:id/processed/:postId',
        id: RouteName.ContentSourceProcessedPost,
        handle: { title: 'Processed post' },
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
        handle: { title: 'Post' },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/PostPage.vue'),
          (route) => ({
            contentSourceId: String(route.params['id'] ?? ''),
            postId: String(route.params['postId'] ?? ''),
          }),
        ),
      },
      contentSourceTab('sources/:id/runs', RouteName.ContentSourceRuns, 'Runs', ContentSourceTab.Runs),
      { path: 'sources/:id/activity', redirect: { name: RouteName.ContentSourceRuns } },
      contentSourceTab(
        'sources/:id/pipelines',
        RouteName.ContentSourcePipelines,
        'Pipelines',
        ContentSourceTab.Pipelines,
      ),
      {
        path: 'sources/:id/pipelines/:runId',
        id: RouteName.ContentSourceRun,
        handle: { title: 'Run audit' },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/RunPage.vue'),
          (route) => ({
            contentSourceId: String(route.params['id'] ?? ''),
            runId: String(route.params['runId'] ?? ''),
          }),
        ),
      },
      contentSourceTab('sources/:id/settings', RouteName.ContentSourceSettings, 'Settings', ContentSourceTab.Settings),
      {
        path: PipelinesPath,
        id: RouteName.Pipelines,
        handle: { title: 'Pipelines', description: 'Monitor runs and open a pipeline to inspect its stages.' },
        lazy: lazyRoute(() => import('../../presentation/console/pages/PipelinesPage.vue')),
      },
      pipelinePage(PipelinePath, RouteName.Pipeline, 'Pipeline'),
      pipelinePage(`${PipelinePath}/logs`, RouteName.PipelineLogs, 'Logs', PipelineTab.Logs),
      pipelinePage(
        `${PipelinePath}/discoveries`,
        RouteName.PipelineDiscoveries,
        'Discoveries',
        PipelineTab.Discoveries,
      ),
      pipelinePage(`${PipelinePath}/runs/:runId`, RouteName.PipelineRun, 'Run audit', PipelineTab.Logs),
      pipelinePage(StagePath, RouteName.PipelineStage, 'Stage details'),
      pipelinePage(`${StagePath}/logs`, RouteName.PipelineStageLogs, 'Logs', PipelineTab.Logs),
      pipelinePage(
        `${StagePath}/discoveries`,
        RouteName.PipelineStageDiscoveries,
        'Discoveries',
        PipelineTab.Discoveries,
      ),
      pipelinePage(`${StagePath}/runs/:runId`, RouteName.PipelineStageRun, 'Run audit', PipelineTab.Logs),
      {
        path: 'subjects',
        id: RouteName.Subjects,
        handle: {
          title: 'Subjects',
          description: 'The events and listings posts are about, each across its years and sources.',
        },
        lazy: lazyRoute(() => import('../../presentation/console/pages/SubjectsPage.vue')),
      },
      {
        path: 'subjects/:id',
        id: RouteName.Subject,
        handle: { title: 'Subject' },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/SubjectPage.vue'),
          (route) => ({ subjectId: String(route.params['id'] ?? '') }),
        ),
      },
      {
        path: 'subscribers',
        id: RouteName.Subscribers,
        handle: {
          title: 'Subscribers',
          description: 'The products that receive posts, and the source and section each one follows.',
        },
        lazy: lazyPage(
          () => import('../../presentation/console/pages/SubscribersPage.vue'),
          (route) => ({ section: typeof route.query['section'] === 'string' ? route.query['section'] : undefined }),
        ),
      },
      {
        path: 'access',
        id: RouteName.Access,
        handle: { title: 'Access', description: 'What this session may do, and the workspaces it sees.' },
        lazy: lazyRoute(() => import('../../presentation/console/pages/AccessPage.vue')),
      },
      {
        path: 'settings/media',
        id: RouteName.Media,
        handle: { title: 'Media', description: 'The image sizes made for newly collected post photos.' },
        lazy: lazyRoute(() => import('../../presentation/console/pages/MediaPage.vue')),
      },
      ...RemovedPages.map((path) => ({ path, redirect: { name: RouteName.Sources } })),
    ],
  },
];

/** Creates the app's router over `history`: the browser's in the app, memory in tests. */
export function createWebRouter(history: RouterHistoryMode = RouterHistoryMode.Browser) {
  return createAppRouter(routes, { titleSuffix: 'SCFD', routePersistence: false, history });
}
