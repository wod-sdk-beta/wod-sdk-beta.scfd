import { flushPromises, mount } from '@vue/test-utils';
import { ZoomIn } from 'lucide-vue-next';
import { hasIcon } from './Icons';
import { spokenText } from './SpokenText';
import { createFeedbackBus, NoticeTone } from '@wod-sdk-beta/fe/feedback';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, isReadonly, shallowRef, type VNodeChild } from 'vue';
import ScfdConnectPanel from '../src/admin/scfdConsole/ScfdConnectPanel.vue';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import HomePanel from '../src/admin/scfdConsole/HomePanel.vue';
import PipelinePanel from '../src/admin/scfdConsole/PipelinePanel.vue';
import PostPanel from '../src/admin/scfdConsole/PostPanel.vue';
import ContentSourcePanel from '../src/admin/scfdConsole/ContentSourcePanel.vue';
import ContentSourcePostsTab from '../src/admin/scfdConsole/ContentSourcePostsTab.vue';
import ContentSourcesGallery from '../src/admin/scfdConsole/ContentSourcesGallery.vue';
import AccessPanel from '../src/admin/scfdConsole/AccessPanel.vue';
import AvailableContentSources from '../src/admin/scfdConsole/AvailableContentSources.vue';
import SubscribersPanel from '../src/admin/scfdConsole/SubscribersPanel.vue';
import type { ScfdConsole, ScfdConsoleOptions } from '../src/admin';
import type {
  RunModel,
  ScheduleModel,
  ContentSourceOverviewModel,
  ContentSourcePostModel,
  ContentSourcePostQuery,
  ContentSourceStatus,
} from '../src/contracts';
import type { PipelineStageModel } from '../src/contracts/PipelineStagesModel';
import { createScfdClient } from '../src/kit';
import { continuationSize } from '@wod-sdk-beta/fe/foundation/virtualization';
import { PipelinePollMs } from '../src/admin/scfdConsole/UsePipelineStages';
import { isFailedRun } from '../src/admin/scfdConsole/ConsoleFormat';
import { statusWords } from '../src/admin/scfdConsole/RunWords';
import { whenOf } from '../src/admin/scfdConsole/DateWords';
import { FetchOutcomeType, RunReasonType } from '../src/contracts';
import { StageLimits } from './StageLimits';
import { loadViews } from './LoadedViews';

beforeAll(loadViews);

const wrappers: ReturnType<typeof mount>[] = [];
/** The fixture's collections are dated 2026-11-10, so the clock is pinned there and "today" labels hold. */
beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date('2026-11-10T12:00:00Z'));
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  window.sessionStorage.clear();
  vi.unstubAllGlobals();
  vi.useRealTimers();
});

/** The adapter's sections of the fixture source: Fashion is collected, Theatre and Concerts are not. */
const sections = [
  { label: 'Fashion', url: 'https://www.afisha.uz/ru/fashion' },
  { label: 'Theatre', url: 'https://www.afisha.uz/ru/theatre' },
  { label: 'Concerts', url: 'https://www.afisha.uz/ru/concerts' },
];

/** Afisha.uz, collected: its last collection found 4 new of 23 and stopped at its page limit. */
const collected = {
  contentSourceId: 'source-1',
  isAvailable: true,
  name: 'Afisha.uz',
  key: 'www_afisha_uz',
  platformInstanceType: 'other',
  url: 'https://www.afisha.uz/',
  readMethod: 'page',
  contentPublisherId: 'group-1',
  status: 'healthy',
  contentSourceStatus: 'active',
  lastPostFollowUpCapture: {
    runId: 'run-1',
    triggerType: 'schedule',
    pipelineId: 'pipeline-1',
    at: '2026-11-10T08:12:00Z',
    status: 'partial',
    reasonType: RunReasonType.PageLimit,
    newPosts: 4,
    found: 23,
  },
  lastSuccessfulPostFollowUpCapture: {
    runId: 'run-1',
    triggerType: 'schedule',
    pipelineId: 'pipeline-1',
    at: '2026-11-10T08:12:00Z',
    status: 'partial',
    reasonType: RunReasonType.PageLimit,
    newPosts: 4,
    found: 23,
  },
  nextPostFollowUpCaptureAt: '2026-11-10T14:12:00Z',
  processedCount: 3,
  newPostsDaily: [0, 1, 0, 2, 0, 0, 3, 1, 0, 0, 1, 0, 2, 4],
  sections: [
    {
      pipelineId: 'pipeline-1',
      name: 'Afisha · Ocharo',
      label: 'Fashion',
      locale: 'ru',
      url: 'https://www.afisha.uz/ru/fashion',
      isCollecting: true,
      isPaused: false,
      captureEvery: 'PT6H',
      checkEvery: 'P1D',
      maxPages: 5,
      lastRun: {
        runId: 'run-1',
        triggerType: 'schedule',
        pipelineId: 'pipeline-1',
        type: 'capture',
        at: '2026-11-10T08:12:00Z',
        status: 'partial',
        reasonType: RunReasonType.PageLimit,
        newPosts: 4,
        found: 23,
      },
      nextDueAt: '2026-11-10T14:12:00Z',
      posts: 4,
      subscribers: 1,
    },
  ],
  health: { hostKey: 'www.afisha.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

/** Afisha Telegram, never collected. */
const idle = {
  contentSourceId: 'source-2',
  isAvailable: true,
  name: 'Afisha Telegram',
  key: 'afisha_uz',
  platformInstanceType: 'telegram',
  url: 'https://t.me/afisha_uz',
  readMethod: 'page',
  contentPublisherId: 'group-1',
  status: 'idle',
  contentSourceStatus: 'active',
  newPostsDaily: Array.from({ length: 14 }, () => 0),
  sections: [],
  health: { hostKey: 't.me', minDelayMs: 5000, consecutiveFailures: 0 },
};

/** Afisha.uz's Overview summary: Fashion runs Post Preview Capture every two hours; its last run hit the page limit. */
const summary = {
  contentSourceId: 'source-1',
  sections: [
    {
      pipelineId: 'pipeline-1',
      name: 'Afisha · Ocharo',
      url: 'https://www.afisha.uz/ru/fashion',
      subscribers: 1,
      stages: [
        {
          type: 'postPreviewCapture',
          modeType: 'scheduled',
          every: 'PT2H',
          nextDueAt: '2026-11-10T14:10:00Z',
          isOverdue: false,
          lastRun: {
            runId: 'run-1',
            pipelineId: 'pipeline-1',
            at: '2026-11-10T08:12:00Z',
            status: 'partial',
            reasonType: RunReasonType.PageLimit,
            newPosts: 4,
            found: 23,
          },
        },
        { type: 'postFollowUpCapture', modeType: 'onDemand', isOverdue: false, pending: 0 },
        { type: 'postContentProcessing', modeType: 'onDemand', isOverdue: false },
      ],
    },
  ],
  attention: [],
  days: [],
};

/** Serves `GET /api/content-sources/{id}/runs` from `GET /api/runs`, paged like the server; `pages` records queries. */
function withContentSourceRuns(fetch: typeof globalThis.fetch, pages: URLSearchParams[] = []): typeof globalThis.fetch {
  return async (input, init) => {
    const url = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
    const method = input instanceof Request ? input.method : (init?.method ?? 'GET');
    if (method !== 'GET' || !/^\/api\/content-sources\/[^/]+\/runs$/.test(url.pathname)) return fetch(input, init);
    pages.push(url.searchParams);
    const listed = await fetch('/api/runs');
    if (!listed.ok) return listed;
    const attention = (run: RunModel) => run.isAttentionNeeded ?? isFailedRun(run);
    const runs = ((await listed.json()) as { data: RunModel[] }).data
      .map((run) => ({ ...run, isAttentionNeeded: attention(run) }))
      .sort((a, b) => b.queuedAtUtc.localeCompare(a.queuedAtUtc) || b.id.localeCompare(a.id));
    const pipelineId = url.searchParams.get('pipelineId');
    const needsAttention = url.searchParams.get('isAttentionNeeded');
    const matching = runs.filter(
      (run) =>
        (!pipelineId || run.pipelineId === pipelineId) &&
        (needsAttention === null || run.isAttentionNeeded === (needsAttention === 'true')),
    );
    const start = Number(url.searchParams.get('pageToken') ?? 0);
    const size = Number(url.searchParams.get('pageSize') ?? 30);
    const pipelines = [...new Set(runs.map((run) => run.pipelineId))].sort().map((id) => ({
      pipelineId: id,
      all: runs.filter((run) => run.pipelineId === id).length,
      needsAttention: runs.filter((run) => run.pipelineId === id && run.isAttentionNeeded).length,
    }));
    return Response.json({
      data: {
        items: matching.slice(start, start + size),
        pageSize: size,
        ...(start + size < matching.length ? { nextPageToken: String(start + size) } : {}),
        totalCount: matching.length,
        counts: { all: runs.length, needsAttention: runs.filter((run) => run.isAttentionNeeded).length, pipelines },
      },
    });
  };
}

/** Replies as a small complete service, with no real network; `calls` records every write. */
/** `groups: 2` files the idle Telegram source under a second group, so the page shows group tiles. */
function fixtureFetch({ groups = 1, pauseIdle = false }: { groups?: 1 | 2; pauseIdle?: boolean } = {}) {
  return vi.fn(
    withContentSourceRuns(async (input: RequestInfo | URL, init?: RequestInit) => {
      const url = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
      const method = input instanceof Request ? input.method : (init?.method ?? 'GET');
      const queryingPosts = url.pathname === '/api/content-sources/source-1/posts/query';
      const path = queryingPosts ? '/api/content-sources/source-1/posts' : url.pathname;
      if (path.endsWith('/capabilities'))
        return Response.json({
          data: {
            contentSourceId: 'source-1',
            adapterKey: 'afisha-uz',
            canScopeByPath: true,
            workTypes: ['capture', 'check'],
            configuration: { displayName: 'Afisha', readinessType: 'ready', scopeSchema: { sections } },
          },
        });
      if (path === '/api/pipelines' && method === 'POST')
        return Response.json({
          data: {
            id: 'pipeline-2',
            name: 'Afisha.uz · Theatre',
            status: 'active',
            contentSourceId: 'source-1',
            scope: {},
            limits: {},
            schedules: [],
          },
        });
      if (path === '/api/runs' && method === 'POST') return Response.json({ data: { id: 'run-9', status: 'queued' } });
      const body =
        path === '/api/content-sources'
          ? [
              {
                id: 'source-1',
                key: 'www_afisha_uz',
                platformInstanceType: 'other',
                url: 'https://www.afisha.uz/',
                readMethod: 'page',
                status: 'active',
              },
              {
                id: 'source-2',
                key: 'afisha_uz',
                platformInstanceType: 'telegram',
                url: 'https://t.me/afisha_uz',
                readMethod: 'page',
                status: pauseIdle ? 'paused' : 'active',
              },
            ]
          : path === '/api/content-sources/overview'
            ? [collected, groups === 2 ? { ...idle, contentPublisherId: 'group-2' } : idle]
            : path === '/api/content-publishers'
              ? [
                  { id: 'group-1', key: 'afisha', name: 'Afisha', description: 'Event listings.' },
                  ...(groups === 2 ? [{ id: 'group-2', key: 'telegram_channels', name: 'Telegram channels' }] : []),
                ]
              : path === '/api/pipelines'
                ? [
                    {
                      id: 'pipeline-1',
                      name: 'Afisha · Ocharo',
                      status: 'active',
                      contentSourceId: 'source-1',
                      scope: { url: 'https://www.afisha.uz/ru/fashion', isRestrictedToPath: true, parameters: {} },
                      limits: { maxPages: 5 },
                      steps: {},
                      schedules: [
                        {
                          id: 's-1',
                          type: 'capture',
                          modeType: 'interval',
                          every: 'PT6H',
                          isEnabled: true,
                          timeZone: 'Asia/Tashkent',
                        },
                      ],
                    },
                  ]
                : path === '/api/runs'
                  ? [
                      {
                        id: 'run-1',
                        pipelineId: 'pipeline-1',
                        type: 'capture',
                        status: 'failed',
                        isAttentionNeeded: true,
                        captured: 0,
                        unchanged: 0,
                        discovered: 0,
                        failed: 1,
                        fetchOutcomeType: FetchOutcomeType.FetchTimeout,
                        message: 'the host did not answer within 30 seconds',
                        queuedAtUtc: '2026-11-10T08:00:00Z',
                      },
                    ]
                  : path === '/api/content-sources/source-1/posts'
                    ? [
                        {
                          postId: 'post-1',
                          title: 'Fashion Show Line 2026',
                          type: 'event',
                          status: 'live',
                          revision: 2,
                          firstSeenAt: '2026-11-10T08:11:00Z',
                          lastUpdatedAt: '2026-11-10T08:11:00Z',
                          pipelineId: 'pipeline-1',
                          startsAt: '2099-11-21T12:00:00Z',
                          eventTimingType: 'upcoming',
                          venue: 'Youth Creativity Palace',
                          city: 'Tashkent',
                          url: 'https://www.afisha.uz/ru/fashion/show',
                          imageUrl: 'https://www.afisha.uz/media/show-1.jpg',
                          imageUrls: [
                            'https://www.afisha.uz/media/show-1.jpg',
                            'https://www.afisha.uz/media/show-2.jpg',
                          ],
                        },
                        {
                          postId: 'post-2',
                          title: 'A guide to the season’s fabrics',
                          type: 'article',
                          status: 'live',
                          revision: 1,
                          firstSeenAt: '2026-11-10T08:12:00Z',
                          lastUpdatedAt: '2026-11-10T08:12:00Z',
                          pipelineId: 'pipeline-1',
                          imageUrls: [],
                        },
                      ]
                    : path === '/api/posts/post-1'
                      ? {
                          id: 'post-1',
                          status: 'live',
                          revision: 2,
                          base: {
                            schema: 'wod.post.v1',
                            type: 'event',
                            title: 'Fashion Show Line 2026',
                            media: [
                              { type: 'image', url: 'https://www.afisha.uz/media/show-1.jpg' },
                              { type: 'video', url: 'https://www.afisha.uz/media/teaser.mp4' },
                              { type: 'image', url: 'https://www.afisha.uz/media/show-2.jpg' },
                              { type: 'image', url: 'javascript:alert(1)' },
                              { type: 'image', url: 'https://www.afisha.uz/media/show-3.jpg' },
                            ],
                          },
                          links: [
                            {
                              id: 'link-1',
                              contentSourceId: 'source-1',
                              externalKey: 'show',
                              url: 'https://www.afisha.uz/ru/fashion/show',
                              status: 'live',
                              roleType: 'primary',
                            },
                          ],
                          fieldSources: {},
                          firstSeenAtUtc: '2026-11-10T08:11:00Z',
                          lastUpdatedAtUtc: '2026-11-10T08:11:00Z',
                        }
                      : path === '/api/posts/post-2'
                        ? {
                            id: 'post-2',
                            status: 'live',
                            revision: 1,
                            base: {
                              schema: 'wod.post.v1',
                              type: 'article',
                              title: 'A guide to the season’s fabrics',
                              media: [],
                            },
                            links: [],
                            fieldSources: {},
                            firstSeenAtUtc: '2026-11-10T08:12:00Z',
                            lastUpdatedAtUtc: '2026-11-10T08:12:00Z',
                          }
                        : path === '/api/posts/post-1/revisions'
                          ? [
                              { revision: 2, at: '2026-11-10T08:11:00Z', updatedFields: ['location'] },
                              { revision: 1, at: '2026-11-10T00:20:00Z', updatedFields: ['created'] },
                            ]
                          : [];
      if (queryingPosts) {
        const query = JSON.parse(String(init?.body ?? '{}')) as ContentSourcePostQuery;
        const search = query.search?.toLowerCase() ?? '';
        const all = (body as ContentSourcePostModel[]).filter((post) => !query.postId || query.postId === post.postId);
        const searched = all.filter((post) => post.title?.toLowerCase().includes(search));
        const types = query.filters?.type ?? [];
        const items = searched.filter((post) => !types.length || types.includes(post.type));
        return Response.json({
          data: {
            items,
            matched: items.length,
            total: all.length,
            ignored: [],
            facets: [
              {
                key: 'type',
                options: [
                  { value: 'event', label: 'Event', count: searched.filter((post) => post.type === 'event').length },
                  {
                    value: 'article',
                    label: 'Article',
                    count: searched.filter((post) => (post.type as string) === 'article').length,
                  },
                ],
              },
            ],
            defaultPageSize: 30,
            maxPageSize: 90,
          },
        });
      }
      return Response.json({ data: body });
    }),
  );
}

interface Harness {
  readonly options?: ScfdConsoleOptions;
  readonly signInPath?: string;
  /** The panels the connected session shows. */
  readonly panels: (session: ScfdConsole) => VNodeChild;
}

/** Mounts a console session the way an app composes it: the connect card until connected, then the panels. */
/** A console; a host that passes its own client is an operator's unless the case names another role. */
function mountConsole({ options = {}, signInPath, panels }: Harness) {
  const provided = options.client ? { isOperator: true, ...options } : options;
  const Console = defineComponent({
    setup() {
      return () =>
        h(ScfdConsoleProvider, provided, {
          default: ({ session }: { session: ScfdConsole }) =>
            session.connected.value
              ? [h('button', { type: 'button', onClick: () => session.disconnect() }, 'Disconnect'), panels(session)]
              : h(ScfdConnectPanel, signInPath ? { signInPath } : {}),
        });
    },
  });
  const wrapper = mount(Console, { attachTo: document.body });
  wrappers.push(wrapper);
  return wrapper;
}

function button(wrapper: ReturnType<typeof mount>, text: string) {
  return wrapper.findAll('button').find((item) => item.text() === text);
}

/** A failure that carries the server's own reason in its problem details, as the Hosting controllers send it. */
function refusal(detail: string, status = 409) {
  return ApiFailureFactory.create('http', { status, headers: new Headers() }, { title: 'Refused', status, detail });
}

describe('SCFD console session', () => {
  it('exposes readonly workspace refs while retaining the client and snapshot identities', async () => {
    const client = createScfdClient({ fetch: fixtureFetch() });
    const overview = await client.listContentSourceOverview();
    vi.spyOn(client, 'listContentSourceOverview').mockResolvedValue(overview);
    let current!: ScfdConsole;
    mountConsole({
      options: { client },
      panels: (session) => {
        current = session;
        return null;
      },
    });
    await flushPromises();

    expect(isReadonly(current.client)).toBe(true);
    expect(isReadonly(current.overviews)).toBe(true);
    expect(current.client.value).toBe(client);
    expect(overview.ok).toBe(true);
    if (overview.ok) expect(current.overviews.value).toBe(overview.value);
  });

  it('treats a host session that names no role as not an operator', async () => {
    let current!: ScfdConsole;
    mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }), isOperator: undefined },
      panels: (session) => {
        current = session;
        return h(AccessPanel);
      },
    });
    await flushPromises();

    expect(current.canOperate.value).toBe(false);
    expect(current.can('pipelines:run')).toBe(false);
    expect(current.can('sources:manage')).toBe(false);
    expect(current.can('posts:read')).toBe(true);
    expect(document.body.textContent).toContain('You belong to a subscriber');
  });

  it.each([
    [200, true],
    [403, false],
  ])('asks the server whether the key it connected operates SCFD: catalog %i', async (status, operates) => {
    const pool = fixtureFetch();
    vi.stubGlobal(
      'fetch',
      vi.fn((input: RequestInfo | URL, init?: RequestInit) => {
        const url = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
        if (url.pathname !== '/api/content-sources/catalog') return pool(input, init);
        return Promise.resolve(Response.json(status === 200 ? { data: [] } : { status }, { status }));
      }),
    );
    let current!: ScfdConsole;
    const wrapper = mountConsole({
      panels: (session) => {
        current = session;
        return h(ContentSourcesGallery);
      },
    });
    await wrapper.get('input[type="password"]').setValue('hv_fixture');
    await wrapper.get('form').trigger('submit');
    await flushPromises();

    expect(wrapper.text()).toContain('Afisha.uz');
    expect(current.canOperate.value).toBe(operates);
    expect(current.arePermissionsKnown.value).toBe(operates);
    expect(current.can('sources:manage')).toBe(operates);
    current.disconnect();
    expect(current.canOperate.value).toBe(false);
  });

  it.each([
    ['a 503', () => Promise.resolve(Response.json({ title: 'Down', status: 503 }, { status: 503 }))],
    ['a dropped connection', () => Promise.reject(new TypeError('Failed to fetch'))],
  ])('fails the connect after %s of the catalog, never taking the key for a tenant’s', async (_after, down) => {
    const pool = fixtureFetch();
    let isDown = true;
    vi.stubGlobal(
      'fetch',
      vi.fn((input: RequestInfo | URL, init?: RequestInit) => {
        const url = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
        if (url.pathname !== '/api/content-sources/catalog') return pool(input, init);
        return isDown ? down() : Promise.resolve(Response.json({ data: [] }));
      }),
    );
    let session!: ScfdConsole;
    wrappers.push(
      mount(ScfdConsoleProvider, {
        slots: {
          default: (slot: { session: ScfdConsole }) => {
            session = slot.session;
            return h('div');
          },
        },
      }),
    );
    await session.connect('hv_fixture');

    expect(session.connectFailed.value).toBe(true);
    expect(session.connected.value).toBe(false);
    expect(session.failure.value).toBeTruthy();

    isDown = false;
    await session.retryConnect();

    expect(session.connected.value).toBe(true);
    expect(session.failure.value).toBeNull();
    expect(session.canOperate.value).toBe(true);
  });

  it('lets the key in when the catalog answers 500, which the server gives an operator alone', async () => {
    const pool = fixtureFetch();
    vi.stubGlobal(
      'fetch',
      vi.fn((input: RequestInfo | URL, init?: RequestInit) => {
        const url = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
        if (url.pathname !== '/api/content-sources/catalog') return pool(input, init);
        return Promise.resolve(Response.json({ title: 'Down', status: 500 }, { status: 500 }));
      }),
    );
    let current!: ScfdConsole;
    const wrapper = mountConsole({
      panels: (session) => {
        current = session;
        return null;
      },
    });
    await wrapper.get('input[type="password"]').setValue('hv_fixture');
    await wrapper.get('form').trigger('submit');
    await flushPromises();

    expect(current.connected.value).toBe(true);
    expect(current.canOperate.value).toBe(true);
  });

  it('keeps the typed key after a connect that failed, so it is sent again without typing it', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async () => Response.json({ title: 'Down', status: 503 }, { status: 503 })),
    );
    const wrapper = mountConsole({ panels: () => null });
    await wrapper.get('input[type="password"]').setValue('hv_fixture');
    await wrapper.get('form').trigger('submit');
    await flushPromises();

    expect(wrapper.get<HTMLInputElement>('input[type="password"]').element.value).toBe('hv_fixture');
  });

  it('offers Identity sign-in without requesting an integration key', async () => {
    const wrapper = mountConsole({
      options: { connectionManaged: true },
      signInPath: '/api/identity/sign-in?returnUrl=%2F',
      panels: () => h(HomePanel),
    });
    expect(wrapper.text()).toContain('Sign in to SCFD');
    expect(wrapper.get('a[href="/api/identity/sign-in?returnUrl=%2F"]').text()).toBe('Sign in');
    expect(wrapper.find('input[type="password"]').exists()).toBe(false);
  });

  it('stays disconnected until a key is submitted', async () => {
    const fetch = vi.fn();
    vi.stubGlobal('fetch', fetch);
    const wrapper = mountConsole({ panels: () => h(HomePanel) });
    await flushPromises();
    expect(fetch).not.toHaveBeenCalled();
    expect(wrapper.text()).toContain('Connect to SCFD');
  });

  it('restores an opted-in tab after reload and forgets it on disconnect', async () => {
    vi.stubGlobal('fetch', fixtureFetch());
    const harness = { options: { connectionStorage: window.sessionStorage }, panels: () => h(ContentSourcesGallery) };
    const first = mountConsole(harness);
    await first.get('input[type="password"]').setValue('hv_fixture');
    await first.get('form').trigger('submit');
    await flushPromises();
    expect(first.text()).toContain('Afisha.uz');
    wrappers.pop()?.unmount();

    const restored = mountConsole(harness);
    await flushPromises();
    expect(restored.text()).toContain('Afisha.uz');
    await button(restored, 'Disconnect')!.trigger('click');

    const disconnected = mountConsole(harness);
    await flushPromises();
    expect(disconnected.text()).toContain('Connect to SCFD');
  });

  it('ignores an old overview response after disconnect', async () => {
    let reply!: (value: ReturnType<typeof ResultExtensions.ok<readonly never[]>>) => void;
    const api = createScfdClient({ fetch: fixtureFetch() });
    api.listContentSourceOverview = () =>
      new Promise((resolve) => {
        reply = resolve;
      });
    const wrapper = mountConsole({ options: { client: api }, panels: () => h(ContentSourcesGallery) });
    await flushPromises();
    await button(wrapper, 'Disconnect')!.trigger('click');
    reply(ResultExtensions.ok([]));
    await flushPromises();
    expect(wrapper.text()).toContain('Connect to SCFD');
    expect(wrapper.find('[aria-label="Sources"]').exists()).toBe(false);
  });

  it('reports an action failure and each distinct refresh outage once', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const feedback = createFeedbackBus();
    const notices = vi.fn();
    feedback.subscribe(notices);
    const listContentSources = api.listContentSources;
    const unavailable = ResultExtensions.fail(ApiFailureFactory.create('transport'));
    let current!: ScfdConsole;
    const wrapper = mountConsole({
      options: { client: api, feedback, refreshIntervalMs: 60000 },
      panels: (session) => {
        current = session;
        return [
          h(ContentSourcePanel, { contentSourceId: 'source-1' }),
          h('button', { type: 'button', onClick: session.refresh }, 'Refresh'),
        ];
      },
    });
    await flushPromises();

    api.startRun = async () => ResultExtensions.fail(refusal('Enable this source first.'));
    // The header's run control shows its failure inline, with no notice.
    await wrapper.get('[data-source-strip] button[aria-label="Collect now"]').trigger('click');
    await flushPromises();
    expect(notices).not.toHaveBeenCalled();
    await current.collectNow('source-1');
    await flushPromises();
    expect(notices).toHaveBeenCalledWith(
      expect.objectContaining({ tone: NoticeTone.Danger, title: 'Enable this source first.' }),
    );

    api.listContentSources = async () => unavailable;
    await button(wrapper, 'Refresh')!.trigger('click');
    await flushPromises();
    await button(wrapper, 'Refresh')!.trigger('click');
    await flushPromises();
    expect(notices).toHaveBeenCalledTimes(2);
    expect(notices).toHaveBeenLastCalledWith(
      expect.objectContaining({ tone: NoticeTone.Danger, title: 'Could not refresh the workspace.' }),
    );

    api.listContentSources = listContentSources;
    await button(wrapper, 'Refresh')!.trigger('click');
    await flushPromises();
    api.listContentSources = async () => unavailable;
    await button(wrapper, 'Refresh')!.trigger('click');
    await flushPromises();
    expect(notices).toHaveBeenCalledTimes(3);
  });

  it('shows the server’s own reason for a failed refresh and, without a feedback bus, for a refused action', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const feedback = createFeedbackBus();
    const notices = vi.fn();
    feedback.subscribe(notices);
    let current!: ScfdConsole;
    mountConsole({
      options: { client: api, feedback, refreshIntervalMs: 60000 },
      panels: (session) => {
        current = session;
        return h(ContentSourcesGallery);
      },
    });
    await flushPromises();
    api.listContentSources = async () => ResultExtensions.fail(refusal('The registry is being migrated.', 503));
    await current.refresh();
    await flushPromises();
    expect(notices).toHaveBeenLastCalledWith(
      expect.objectContaining({
        title: 'Could not refresh the workspace.',
        description: 'The registry is being migrated.',
      }),
    );

    const quiet = createScfdClient({ fetch: fixtureFetch() });
    let bare!: ScfdConsole;
    mountConsole({
      options: { client: quiet, refreshIntervalMs: 60000 },
      panels: (session) => {
        bare = session;
        return h(ContentSourcesGallery);
      },
    });
    await flushPromises();
    quiet.startRun = async () => ResultExtensions.fail(refusal('Enable this source first.'));
    await bare.collectNow('source-1');
    await flushPromises();
    expect(bare.failure.value).toBe('Enable this source first.');
  });

  it('keeps a managed connection through a transient connect failure and connects on Retry', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const listContentSources = api.listContentSources;
    api.listContentSources = async () => ResultExtensions.fail(refusal('The service is restarting.', 502));
    const wrapper = mountConsole({
      options: { client: api, connectionManaged: true, refreshIntervalMs: 60000 },
      panels: () => h(ContentSourcesGallery),
    });
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).toBe('The service is restarting.');
    expect(wrapper.text()).not.toContain('Restore the connection through the embedding application.');

    api.listContentSources = listContentSources;
    await button(wrapper, 'Retry')!.trigger('click');
    await flushPromises();
    expect(wrapper.text()).toContain('Afisha.uz');
    expect(wrapper.find('[role="alert"]').exists()).toBe(false);
  });

  it('drops a refused managed connection without a retry', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    api.listContentSources = async () => ResultExtensions.fail(refusal('Your sign-in has expired.', 401));
    const wrapper = mountConsole({
      options: { client: api, connectionManaged: true, refreshIntervalMs: 60000 },
      panels: () => h(ContentSourcesGallery),
    });
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).toBe('Sign in or reconnect to continue.');
    expect(wrapper.text()).toContain('Restore the connection through the embedding application.');
    expect(button(wrapper, 'Retry')).toBeUndefined();
  });

  it('shows the overview before the slower lists land', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    api.listSubscriptions = () => new Promise(() => {});
    let current!: ScfdConsole;
    mountConsole({
      options: { client: api, refreshIntervalMs: 60000 },
      panels: (session) => {
        current = session;
        return null;
      },
    });
    await flushPromises();
    expect(current.subscriptionState.value).toBe('loading');
    expect(current.overviewState.value).toBe('ready');
    expect(current.overviews.value.map((overview) => overview.contentSourceId)).toEqual(['source-1', 'source-2']);
  });

  it('asks again on the next refresh for capabilities whose read failed', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const getContentSourceCapabilities = api.getContentSourceCapabilities;
    const reads = vi.fn(getContentSourceCapabilities);
    api.getContentSourceCapabilities = reads;
    reads.mockImplementationOnce(async () => ResultExtensions.fail(ApiFailureFactory.create('transport')));
    let current!: ScfdConsole;
    mountConsole({
      options: { client: api, refreshIntervalMs: 60000 },
      panels: (session) => {
        current = session;
        return null;
      },
    });
    await flushPromises();
    current.openCapabilities('source-1');
    current.openCapabilities('source-2');
    await flushPromises();
    const failed = Object.keys(current.capabilityErrors.value).filter((id) => current.capabilityErrors.value[id]);
    expect(failed).toHaveLength(1);
    const before = reads.mock.calls.length;
    await current.refresh();
    await flushPromises();
    expect(reads.mock.calls.slice(before).map(([id]) => id)).toEqual(failed);
    expect(current.capabilityErrors.value[failed[0]!]).toBe('');
  });

  it('reads the catalog once when the Available page opens during the first refresh', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const reads = vi.fn(api.listContentSourceCatalog);
    api.listContentSourceCatalog = reads;
    mountConsole({ options: { client: api, refreshIntervalMs: 60000 }, panels: () => h(AvailableContentSources) });
    await flushPromises();
    expect(reads).toHaveBeenCalledTimes(1);
  });

  it('says the subscriptions read failed instead of none, and reads them again on Retry', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const listSubscriptions = api.listSubscriptions;
    api.listSubscriptions = async () => ResultExtensions.fail(ApiFailureFactory.create('transport'));
    const wrapper = mountConsole({
      options: { client: api, refreshIntervalMs: 60000 },
      panels: () => h(SubscribersPanel),
    });
    await flushPromises();
    expect(wrapper.get('[data-subscriptions-failed] [role="alert"]').text()).toBe(
      'The subscriptions could not be loaded.',
    );
    expect(wrapper.text()).not.toContain('No subscriptions in this workspace.');

    api.listSubscriptions = listSubscriptions;
    await wrapper.get('[data-subscriptions-failed] button').trigger('click');
    await flushPromises();
    expect(wrapper.find('[data-subscriptions-failed]').exists()).toBe(false);
    expect(wrapper.text()).toContain('No subscriptions in this workspace.');
  });
});

describe('pipeline activity', () => {
  it('updates the active run and its attempts while keeping a selected historical run in view', async () => {
    vi.useRealTimers();
    vi.useFakeTimers({ toFake: ['setInterval', 'clearInterval'] });
    const fallback = fixtureFetch();
    const startedAt = '2026-11-10T08:12:00Z';
    const finishedAt = '2026-11-10T08:12:16Z';
    const current: RunModel = {
      id: 'current',
      pipelineId: 'pipeline-1',
      type: 'postFollowUpCapture',
      status: 'running',
      triggerType: 'schedule',
      isAttentionNeeded: false,
      queuedAtUtc: startedAt,
      captured: 0,
      unchanged: 0,
      discovered: 0,
      failed: 0,
      pages: 0,
      requests: 0,
      bytes: 0,
    };
    const past: RunModel = {
      ...current,
      id: 'past',
      queuedAtUtc: '2026-11-10T08:10:00Z',
      status: 'failed',
      failed: 1,
      message: 'The source refused the request.',
    };
    const followup: RunModel = { ...current, id: 'followup', queuedAtUtc: finishedAt };
    let finished = false;
    let includeFollowup = false;
    const live = (): RunModel =>
      finished ? { ...current, status: 'completed', captured: 1, requests: 1, finishedAtUtc: finishedAt } : current;
    const runs = () => [...(includeFollowup ? [followup] : []), live(), past];
    const fetch: typeof globalThis.fetch = async (input, init) => {
      const { pathname } = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test');
      const reply = (data: unknown) => Response.json({ data });
      if (pathname === '/api/runs') return reply(runs());
      if (pathname === '/api/pipelines/pipeline-1/stages') {
        const stages: PipelineStageModel[] = [
          {
            type: 'postPreviewCapture',
            isAvailable: true,
            options: { batchSize: 5 },
            limits: StageLimits.postPreviewCapture,
            pending: 0,
            runs: [],
          },
          {
            type: 'postFollowUpCapture',
            isAvailable: true,
            options: { batchSize: 20 },
            limits: StageLimits.postFollowUpCapture,
            pending: 1,
            runs: runs(),
            operationKeys: ['fetch', 'parse-response', 'save-capture'],
          },
          {
            type: 'postContentProcessing',
            isAvailable: true,
            options: { batchSize: 20 },
            limits: StageLimits.postContentProcessing,
            runs: [],
          },
        ];
        return reply(stages);
      }
      if (pathname === '/api/runs/current') return reply(live());
      if (pathname === '/api/runs/followup') return reply(includeFollowup ? followup : undefined);
      if (pathname === '/api/runs/past') return reply(past);
      if (pathname === '/api/runs/current/audit' || pathname === '/api/runs/followup/audit') {
        const ended = finished && pathname === '/api/runs/current/audit';
        return reply([
          {
            workItemId: 'item',
            step: 'detail',
            target: 'https://www.afisha.uz/ru/fashion/show',
            attempt: 1,
            startedAtUtc: startedAt,
            discovered: 0,
            ...(ended ? { finishedAtUtc: finishedAt, outcomeType: 'ok' } : {}),
            operations: [
              {
                key: 'fetch',
                startedAtUtc: startedAt,
                ...(ended
                  ? { finishedAtUtc: finishedAt, result: { status: 'completed', output: 1, httpStatus: 200 } }
                  : {}),
              },
            ],
          },
        ]);
      }
      if (pathname === '/api/runs/past/audit') {
        return reply([
          {
            workItemId: 'refused',
            step: 'detail',
            target: 'https://www.afisha.uz/ru/fashion/old',
            attempt: 1,
            startedAtUtc: past.queuedAtUtc,
            finishedAtUtc: past.queuedAtUtc,
            outcomeType: 'refused',
            httpStatus: 403,
            discovered: 0,
          },
        ]);
      }
      return fallback(input, init);
    };
    const pinned = shallowRef<string>();
    const view = shallowRef<'overview' | 'logs'>('overview');
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () =>
        h(PipelinePanel, {
          pipelineId: 'pipeline-1',
          stage: 'postFollowUpCapture',
          tab: view.value,
          ...(pinned.value ? { runId: pinned.value } : {}),
        }),
    });
    const monitor = () => wrapper.get('[aria-label="Run monitor"]');
    const operation = () => wrapper.get('[data-operation="fetch"]');
    await vi.waitFor(() => expect(operation().attributes('data-state')).toBe('running'));
    expect(wrapper.get('[data-operation="parse-response"]').attributes('data-state')).toBe('pending');
    finished = true;
    await vi.advanceTimersByTimeAsync(PipelinePollMs);
    await vi.waitFor(() => expect(operation().attributes('data-state')).toBe('completed'));
    await operation().trigger('click');
    expect(operation().attributes('aria-pressed')).toBe('true');
    expect(wrapper.get('[aria-label="Step details"]').text()).toContain('HTTP 200');
    view.value = 'logs';
    await vi.waitFor(() => expect(monitor().get('[aria-label="Step attempts"]').text()).toContain('fashion/show'));
    expect(monitor().text()).toContain('Latest run');
    await vi.waitFor(() => expect(monitor().text()).toContain('1 captured'));
    expect(monitor().get('[aria-label="Step attempts"]').text()).toContain('ok');
    expect(monitor().get('[aria-label="Step attempts"]').find('table').exists()).toBe(false);
    expect(monitor().get('[data-work-item="item"]').text()).toContain('https://www.afisha.uz/ru/fashion/show');
    view.value = 'overview';
    await vi.waitFor(() => expect(operation().attributes('data-state')).toBe('completed'));

    pinned.value = 'past';
    await vi.waitFor(() => expect(monitor().text()).toContain('HTTP 403'));
    includeFollowup = true;
    await vi.advanceTimersByTimeAsync(PipelinePollMs);
    expect(monitor().text()).toContain('Selected run');
    expect(monitor().text()).toContain('HTTP 403');
    pinned.value = undefined;
    await vi.waitFor(() => expect(operation().attributes('data-state')).toBe('running'));
  });
});

describe('Sources gallery', () => {
  it('defaults to active sources and can show the rest', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch({ groups: 2, pauseIdle: true }) }) },
      panels: () => h(ContentSourcesGallery),
    });
    await flushPromises();
    const activeOnly = button(wrapper, 'Active only')!;
    expect(activeOnly.attributes('aria-pressed')).toBe('true');
    expect(wrapper.find('article[aria-label="Afisha.uz"]').exists()).toBe(true);
    expect(wrapper.find('article[aria-label="Afisha Telegram"]').exists()).toBe(false);
    await activeOnly.trigger('click');
    expect(activeOnly.attributes('aria-pressed')).toBe('false');
    expect(wrapper.find('article[aria-label="Afisha Telegram"]').exists()).toBe(true);
  });

  it('shows what the last collection found on a collected card, and no collection yet on a never-collected one', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcesGallery, { view: 'cards' }),
    });
    await flushPromises();
    const card = wrapper.get('article[aria-label="Afisha.uz"]');
    expect(card.get('[data-pill="last-collection"]').text()).toContain('3 h · 4 new');
    expect(card.get('[data-pill="last-collection"]').text()).toContain('partial');
    expect(card.get('[data-pill="last-collection"]').attributes('data-variant')).toBe('warning');
    expect(card.text()).not.toContain('next');
    expect(card.text()).toContain('idle');
    expect(card.text()).toContain('Website');

    const never = wrapper.get('article[aria-label="Afisha Telegram"]');
    expect(never.get('[data-pill="last-collection"]').text()).toBe('no collection yet');
    expect(never.get('[data-pill="last-collection"]').attributes('data-variant')).toBe('dashed');
    expect(never.get('[data-read-method]').attributes('data-read-method')).toBe('telegram');
  });

  it('keeps the named heading when one group holds all sources, without a repeated summary tile', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcesGallery, { view: 'cards' }),
    });
    await flushPromises();
    expect(wrapper.find('article[aria-label="Afisha"]').exists()).toBe(false);
    expect(wrapper.get('section header').text()).toContain('Afisha');
    expect(wrapper.find('article[aria-label="Afisha.uz"]').exists()).toBe(true);
    expect(wrapper.find('article[aria-label="Afisha Telegram"]').exists()).toBe(true);
  });

  it('draws a tile and a separator per group once there are two', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch({ groups: 2 }) }) },
      panels: () => h(ContentSourcesGallery, { view: 'cards' }),
    });
    await flushPromises();
    const tile = wrapper.get('article[aria-label="Afisha"]');
    expect(tile.text()).toContain('1 source');
    expect(tile.get('[data-pill="publisher-collection"]').text()).toBe('+4 new · partial');
    expect(wrapper.findAll('section header')).toHaveLength(2);
  });

  it('filters by state with counts and searches by name', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcesGallery, { view: 'rows' }),
    });
    await flushPromises();
    const chips = wrapper
      .get('[aria-label="Filter by state"]')
      .findAll('button')
      .map((chip) => chip.text());
    expect(chips).toEqual([
      'All 2',
      'Running 0',
      'Needs attention 0',
      'Idle 1',
      'Manual or disabled 1',
      'Never collected 1',
    ]);
    await wrapper.findAll('[aria-label="Filter by state"] button')[4]!.trigger('click');
    expect(wrapper.find('li[aria-label="Afisha.uz"]').exists()).toBe(false);
    expect(wrapper.find('li[aria-label="Afisha Telegram"]').exists()).toBe(true);
  });

  it('gathers the sources never collected, one whose only run failed among them', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const failed = {
      ...idle,
      contentSourceId: 'source-3',
      name: 'Afisha Instagram',
      status: 'needsAttention',
      lastPostFollowUpCapture: { ...collected.lastPostFollowUpCapture, status: 'failed' },
    };
    vi.spyOn(api, 'listContentSourceOverview').mockResolvedValue(
      ResultExtensions.ok([collected, idle, failed] as unknown as ContentSourceOverviewModel[]),
    );
    const wrapper = mountConsole({
      options: { client: api },
      panels: () => h(ContentSourcesGallery, { view: 'rows' }),
    });
    await flushPromises();
    // The third source is not a registered one, so `Active only` would leave it out.
    await button(wrapper, 'Active only')!.trigger('click');
    const pill = wrapper.get('[aria-label="Filter by state"] [data-filter-option="neverCollected"]');
    expect(pill.text()).toBe('Never collected 2');
    await pill.trigger('click');
    expect(wrapper.find('li[aria-label="Afisha.uz"]').exists()).toBe(false);
    expect(wrapper.find('li[aria-label="Afisha Telegram"]').exists()).toBe(true);
    expect(wrapper.find('li[aria-label="Afisha Instagram"]').exists()).toBe(true);
  });

  it.each([
    ['rows', 'li'],
    ['cards', 'article'],
  ] as const)(
    'keeps a source this host has not loaded in All and in search, and out of every state count, as %s',
    async (view, element) => {
      const api = createScfdClient({ fetch: fixtureFetch() });
      vi.spyOn(api, 'listContentSourceOverview').mockResolvedValue(
        ResultExtensions.ok([
          {
            ...collected,
            isAvailable: false,
            status: 'needsAttention',
            // A run the source left queued: its last success stands in for it.
            lastPostFollowUpCapture: { ...collected.lastPostFollowUpCapture, runId: 'run-2', status: 'queued' },
          },
          idle,
        ] as unknown as ContentSourceOverviewModel[]),
      );
      const wrapper = mountConsole({
        options: { client: api },
        panels: () => h(ContentSourcesGallery, { view }),
      });
      await flushPromises();
      const chips = () =>
        wrapper
          .get('[aria-label="Filter by state"]')
          .findAll('button')
          .map((chip) => chip.text());

      expect(chips()).toEqual([
        'All 2',
        'Running 0',
        'Needs attention 0',
        'Idle 0',
        'Manual or disabled 1',
        'Never collected 1',
      ]);
      const shown = wrapper.get(`${element}[aria-label="Afisha.uz"]`);
      expect(shown.get('[data-source-unavailable]').text()).toContain('not available');
      expect(shown.text()).toContain('This host has not loaded the package that reads this source.');
      expect(shown.get('[data-pill="last-collection"]').text()).toContain('4 new');
      await wrapper.get('input[type="search"]').setValue('afisha.uz');
      await flushPromises();
      expect(wrapper.find(`${element}[aria-label="Afisha.uz"]`).exists()).toBe(true);
    },
  );
});

describe('source review behavior', () => {
  it('says how a source is read in Settings, with no source switch', async () => {
    const api = createScfdClient({ fetch: fixtureFetch() });
    const wrapper = mountConsole({
      options: { client: api, isOperator: true },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'settings' }),
    });
    await flushPromises();
    expect(wrapper.find('header[aria-label="Source"] [role="switch"]').exists()).toBe(false);
    const reading = wrapper.get('[aria-label="Reading"]');
    expect(reading.find('input[type="checkbox"], [role="switch"]').exists()).toBe(false);
  });

  it.each([undefined, 'group-1'])(
    'keeps current scroll and filters after a refresh recovers (group %s)',
    async (focusPublisher) => {
      const api = createScfdClient({ fetch: fixtureFetch({ groups: 2 }) });
      let session!: ScfdConsole;
      const wrapper = mountConsole({
        options: { client: api },
        panels: (current) => {
          session = current;
          return h('section', { 'data-scroller': '', style: 'overflow-y: auto; height: 200px' }, [
            h(ContentSourcesGallery, { focusPublisher }),
          ]);
        },
      });
      await flushPromises();
      await wrapper.get('input[aria-label="Search sources"]').setValue('Telegram');
      const scroller = wrapper.get('[data-scroller]').element;
      scroller.scrollTop = 475;
      const overview = vi.spyOn(api, 'listContentSourceOverview');
      overview.mockResolvedValueOnce(ResultExtensions.fail(ApiFailureFactory.create('protocol')));
      await session.refresh();
      await flushPromises();
      expect(wrapper.text()).toContain('The sources could not be refreshed. This is the last good read.');
      await session.refresh();
      await flushPromises();
      expect(scroller.scrollTop).toBe(475);
      expect((wrapper.get('input[aria-label="Search sources"]').element as HTMLInputElement).value).toBe('Telegram');
    },
  );

  it.each<ContentSourceStatus>(['unavailable', 'previewUnavailable', 'quotaExhausted', 'retired'])(
    'says why in Settings, with no source switch, when the source is %s',
    async (contentSourceState) => {
      const api = createScfdClient({ fetch: fixtureFetch() });
      vi.spyOn(api, 'listContentSourceOverview').mockResolvedValue(
        ResultExtensions.ok([
          { ...collected, contentSourceStatus: contentSourceState } as unknown as ContentSourceOverviewModel,
        ]),
      );
      const wrapper = mountConsole({
        options: { client: api, isOperator: true },
        panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'settings' }),
      });
      await flushPromises();
      expect(wrapper.find('header[aria-label="Source"] [role="switch"]').exists()).toBe(false);
      const reading = wrapper.get('[aria-label="Reading"]');
      expect(reading.find('input[type="checkbox"], [role="switch"]').exists()).toBe(false);
      expect(reading.text()).toContain('Its reading state cannot be changed here.');
    },
  );

  it('reads the summary only while the Overview is open, without a notice about an active source', async () => {
    const base = fixtureFetch();
    const read: string[] = [];
    const fetch: typeof globalThis.fetch = (input, init) => {
      const { pathname } = new URL(String(input), 'https://scfd.example.test');
      if (pathname !== '/api/content-sources/source-1/summary') return base(input, init);
      read.push(pathname);
      return Promise.resolve(Response.json({ data: summary }));
    };
    const api = createScfdClient({ fetch });
    vi.spyOn(api, 'listContentSourceOverview').mockResolvedValue(
      ResultExtensions.ok([{ ...collected, contentSourceStatus: 'active' } as ContentSourceOverviewModel]),
    );
    const tab = shallowRef<'overview' | 'posts'>('posts');
    const wrapper = mountConsole({
      options: { client: api },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: tab.value }),
    });
    await flushPromises();
    expect(read).toEqual([]);
    tab.value = 'overview';
    await flushPromises();
    expect(read).toHaveLength(1);
    expect(wrapper.find('[data-overview-panel="pipelines"]').exists()).toBe(false);
    expect(wrapper.find('[data-stage-cell]').exists()).toBe(false);
    expect(wrapper.get('[aria-label="Attention"]').text()).toContain('Nothing needs attention');
    expect(wrapper.text()).not.toContain('This source is');
    expect(wrapper.find('[aria-label="Health"]').exists()).toBe(false);
    expect(wrapper.find('[aria-label="New posts"]').exists()).toBe(false);
    tab.value = 'posts';
    await flushPromises();
    expect(read).toHaveLength(1);
  });

  it('remembers the source query, group collapse and scroll while opening a detail', async () => {
    const page = shallowRef('sources');
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch({ groups: 2 }) }) },
      panels: () =>
        page.value === 'sources'
          ? h('section', { 'data-scroller': '', style: 'overflow-y: auto; height: 200px' }, [h(ContentSourcesGallery)])
          : h('div', 'Detail'),
    });
    await flushPromises();
    await wrapper.get('input[aria-label="Search sources"]').setValue('afisha');
    const group = wrapper.get('#publisher-group-1 header button');
    await group.trigger('click');
    expect(group.attributes('aria-expanded')).toBe('false');
    wrapper.get('[data-scroller]').element.scrollTop = 350;
    page.value = 'detail';
    await flushPromises();
    page.value = 'sources';
    await flushPromises();
    expect((wrapper.get('input[aria-label="Search sources"]').element as HTMLInputElement).value).toBe('afisha');
    expect(wrapper.get('#publisher-group-1 header button').attributes('aria-expanded')).toBe('false');
    expect(wrapper.get('[data-scroller]').element.scrollTop).toBe(350);
    expect(wrapper.get('article[aria-label="Afisha"]').text()).toContain('1 of 1 source match');
  });

  it('names a bare group and focuses its heading when opened externally', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcesGallery, { focusPublisher: 'group-1' }),
    });
    await flushPromises();
    const section = wrapper.get('#publisher-group-1');
    const heading = wrapper.get(`#${section.attributes('aria-labelledby')}`);
    expect(heading.text()).toBe('Afisha');
    expect(document.activeElement).toBe(heading.element);
  });

  it('shows source-load failure instead of an empty match list', async () => {
    const base = fixtureFetch();
    const fetch: typeof globalThis.fetch = (input, init) =>
      new URL(String(input), 'https://scfd.example.test').pathname === '/api/content-sources/overview'
        ? Promise.resolve(Response.json({ message: 'Unavailable' }, { status: 503 }))
        : base(input, init);
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () => h(ContentSourcesGallery),
    });
    await flushPromises();
    expect(wrapper.text()).toContain('The sources could not be loaded.');
    expect(wrapper.text()).not.toContain('No source matches');
    expect(wrapper.get('input[aria-label="Search sources"]').attributes('placeholder')).toBe('Search sources');
    expect(button(wrapper, 'Retry')).toBeDefined();
  });

  it.each([
    { permissions: ['sources:manage'], source: true, pipelines: false },
    { permissions: ['pipelines:manage'], source: false, pipelines: true },
  ])('shows only settings granted by $permissions', async ({ permissions, source, pipelines }) => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }), isOperator: true, permissions },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'settings' }),
    });
    await flushPromises();
    expect(wrapper.find('[role="tab"][data-state="active"]').text()).toBe('Settings');
    expect(wrapper.find('[aria-label="Publisher"]').exists()).toBe(source);
    expect(wrapper.find('[aria-label="Reading"]').exists()).toBe(source);
    expect(wrapper.find('[aria-label="Sections"]').exists()).toBe(pipelines);
  });

  it('shows unavailable runs with retry instead of No collections yet', async () => {
    const base = fixtureFetch();
    let failing = true;
    const fetch: typeof globalThis.fetch = (input, init) =>
      failing && new URL(String(input), 'https://scfd.example.test').pathname === '/api/content-sources/source-1/runs'
        ? Promise.resolve(Response.json({ message: 'Unavailable' }, { status: 503 }))
        : base(input, init);
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    await flushPromises();
    expect(wrapper.text()).toContain('Could not load runs');
    expect(wrapper.text()).not.toContain('No collections yet');
    expect(wrapper.find('table[aria-label="Runs"]').exists()).toBe(false);
    failing = false;
    await wrapper.get('button[aria-label="Refresh runs"]').trigger('click');
    await flushPromises();
    expect(wrapper.text()).not.toContain('Could not load runs');
    expect(wrapper.get('table[aria-label="Runs"]').findAll('tbody tr[role="row"]').length).toBeGreaterThan(0);
  });
});

/** Mounts a source's Settings with the fixture pipeline's schedules replaced by `schedules(capture)`. */
async function mountSettings(schedules: (capture: ScheduleModel) => ScheduleModel[]) {
  const base = fixtureFetch();
  const { data: pipelines } = (await (await base('/api/pipelines')).json()) as {
    data: { schedules: ScheduleModel[] }[];
  };
  pipelines[0]!.schedules = schedules(pipelines[0]!.schedules[0]!);
  const fetch: typeof globalThis.fetch = (input, init) =>
    new URL(String(input), 'https://scfd.example.test').pathname === '/api/pipelines'
      ? Promise.resolve(Response.json({ data: pipelines }))
      : base(input, init);
  const wrapper = mountConsole({
    options: {
      client: createScfdClient({ fetch }),
      isOperator: true,
      navigation: {
        href: (place) => (place.kind === 'source' ? `/sources/${place.id}/${place.tab}` : '/'),
        go: vi.fn(),
      },
    },
    panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'settings' }),
  });
  await flushPromises();
  return wrapper;
}

describe('a source', () => {
  it('splits a failed run into its kind as a label and its message as a sentence', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    await flushPromises();
    const toggle = wrapper.get('button[aria-controls^="run-detail-"]');
    expect(toggle.attributes('aria-expanded')).toBe('false');
    await toggle.trigger('click');
    expect(toggle.attributes('aria-expanded')).toBe('true');
    const problem = wrapper.get('[data-run-problem]');
    expect(problem.get('[data-problem-label]').text()).toBe('timed out');
    expect(problem.get('[data-problem-sentence]').text()).toBe('The host did not answer within 30 seconds.');
    expect(wrapper.get('table[aria-label="Runs"]').text()).toContain('Fashion');
  });

  it("names a run's stage pipeline by its initials under its section, in full in its tooltip and accessible name", async () => {
    const runs = [
      {
        ...runOf('run-preview', 'completed', 'exhausted'),
        type: 'postPreviewCapture',
        queuedAtUtc: '2026-11-11T08:00:00Z',
      },
      runOf('run-legacy', 'completed', 'exhausted'),
    ] as RunModel[];
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fetchWithRuns(runs) }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    await flushPromises();
    const table = wrapper.get('table[aria-label="Runs"]');
    const stage = table.get('[data-run-stage="postPreviewCapture"]');
    expect(stage.get('[aria-hidden="true"]').text()).toBe('PPC');
    expect(spokenText(stage.element)).toBe('Post Preview Capture');
    expect(stage.attributes('tabindex')).toBe('0');
    expect(table.find('[aria-label="Open post preview capture run audit"]').exists()).toBe(true);
    expect(table.get('[data-run-stage="capture"]').text()).toBe('Full collection');
    await stage.trigger('focus');
    await vi.waitFor(() =>
      expect(document.body.querySelector('[role="tooltip"]')?.textContent).toBe('Post Preview Capture'),
    );
  });

  it('reads a queued or running run of a source this host has not loaded as not available', async () => {
    const api = createScfdClient({
      fetch: fetchWithRuns([runOf('run-queued', 'queued'), runOf('run-running', 'running')]),
    });
    vi.spyOn(api, 'listContentSourceOverview').mockResolvedValue(
      ResultExtensions.ok([{ ...collected, isAvailable: false }] as unknown as ContentSourceOverviewModel[]),
    );
    const wrapper = mountConsole({
      options: { client: api },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    await flushPromises();
    const found = wrapper.findAll('table[aria-label="Runs"] [data-run-found]').map((cell) => cell.text());
    expect(found).toEqual(['not available', 'not available']);
  });

  it.each([
    ['only that it is paused', {}, 'paused'],
    [
      'until when and why',
      { pausedUntil: '2100-01-01T10:00:00Z', pauseReasonType: 'rateLimited' },
      `paused until ${whenOf('2100-01-01T10:00:00Z')} · rate limited`,
    ],
  ])('shows a paused run an unloaded source left behind by the server pause: %s', async (_, pause, words) => {
    const api = createScfdClient({ fetch: fetchWithRuns([runOf('run-paused', 'paused')]) });
    vi.spyOn(api, 'listContentSourceOverview').mockResolvedValue(
      ResultExtensions.ok([
        { ...collected, isAvailable: false, health: { ...collected.health, ...pause } },
      ] as unknown as ContentSourceOverviewModel[]),
    );
    const wrapper = mountConsole({
      options: { client: api },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    await flushPromises();
    const found = wrapper
      .get('table[aria-label="Runs"] [data-run-found]')
      .text()
      .replace(/\s*·\s*/g, ' · ');
    expect(found).toBe(words);
  });

  it('turns a section on by creating its collection from the section URL, never a typed one', async () => {
    const fetch = fixtureFetch();
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }), isOperator: true },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'settings' }),
    });
    await flushPromises();
    const settings = wrapper.get('[aria-label="Sections"]');
    expect(settings.findAll('input[type="url"], input[placeholder*="URL" i]')).toHaveLength(0);
    await settings.get('[data-section="https://www.afisha.uz/ru/theatre"] input').trigger('click');
    await flushPromises();
    const call = fetch.mock.calls.find(
      ([input, init]) =>
        new URL(String(input), 'https://scfd.example.test').pathname === '/api/pipelines' && init?.method === 'POST',
    );
    expect(call).toBeDefined();
    const body = JSON.parse(String(call![1]?.body));
    expect(body).not.toHaveProperty('name');
    expect(body).toMatchObject({
      contentSourceId: 'source-1',
      scope: { url: 'https://www.afisha.uz/ru/theatre', isRestrictedToPath: true },
      schedules: [{ type: 'capture', modeType: 'interval', every: 'PT6H', isEnabled: true }],
    });
  });

  it('keeps Settings and Collect now away from a session that does not operate SCFD', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }), isOperator: false },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1' }),
    });
    await flushPromises();
    expect(wrapper.findAll('[role="tab"]').map((tab) => tab.text())).toEqual([
      'Overview',
      'Posts',
      'Processed',
      'Pipelines',
      'Runs',
    ]);
    expect(wrapper.find('[data-source-strip] button[aria-label="Collect now"]').exists()).toBe(false);
  });

  it('queues one collection for every collected section', async () => {
    const fetch = fixtureFetch();
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }), isOperator: true },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1' }),
    });
    await flushPromises();
    await wrapper.get('[data-source-strip] button[aria-label="Collect now"]').trigger('click');
    await flushPromises();
    const runs = fetch.mock.calls.filter(
      ([input, init]) =>
        new URL(String(input), 'https://scfd.example.test').pathname === '/api/runs' && init?.method === 'POST',
    );
    expect(runs.map(([, init]) => JSON.parse(String(init?.body)))).toEqual([
      { pipelineId: 'pipeline-1', type: 'capture' },
    ]);
  });

  it('shows compact collection times in the header, with no switch to pause the source', async () => {
    const base = fixtureFetch();
    const fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const { pathname } = new URL(String(input), 'https://scfd.example.test');
      if (pathname === '/api/content-sources/overview')
        return Response.json({ data: [{ ...collected, contentSourceStatus: 'active' }, idle] });
      return base(input, init);
    });
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }), isOperator: true },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1' }),
    });
    await flushPromises();
    const header = wrapper.get('header[aria-label="Source"]');
    const last = header.get('[data-source-reading]');
    const next = header.get('[data-source-run]');
    expect(spokenText(header.get('[data-source-state]').element)).toMatch(/^Website · /);
    expect(header.findAll('[data-variant="outline"]').some((pill) => pill.text() === 'Website')).toBe(false);
    expect(last?.text()).toMatch(/3 h$/);
    expect(next?.text()).toMatch(/2 h 12 min$/);
    last.element.dispatchEvent(new PointerEvent('pointerenter'));
    await vi.waitFor(() =>
      expect(document.body.querySelector('[role="tooltip"]')?.textContent).toContain('Last successful collection'),
    );
    const lines = [...document.body.querySelectorAll('[role="tooltip"] [data-tooltip-line]')];
    expect(lines.map((line) => line.textContent?.trim())).toEqual([
      'Last successful collection',
      expect.stringMatching(/ · 4 new$/),
    ]);
    expect(header.find('[role="switch"]').exists()).toBe(false);
  });

  it('says a section is collected by stages, and links it to its pipelines, when Post Preview Capture or Post FollowUp Capture is on', async () => {
    const wrapper = await mountSettings((capture) => [
      { ...capture, isEnabled: false },
      { ...capture, id: 'postFollowUpCapture', type: 'postFollowUpCapture', stage: { batchSize: 5 } },
    ]);
    const staged = wrapper.get('a[href="/sources/source-1/pipelines"]');
    expect(staged.text()).toBe('Collected by stages');
    const row = staged.element.closest('tr')!;
    expect(row.querySelector('[aria-label^="How often"][aria-label$="is collected"]')).toBeNull();
    expect(row.querySelector('[aria-label="Collect Fashion"]')).toBeNull();
    expect(row.querySelector('[aria-label$="is checked for changes"]')).toBeTruthy();
  });

  it('keeps the capture controls on a section whose Post Preview Capture and Post FollowUp Capture stages are off', async () => {
    const wrapper = await mountSettings((capture) => [
      capture,
      { ...capture, id: 'postPreviewCapture', type: 'postPreviewCapture', stage: { batchSize: 5, isDisabled: true } },
      { ...capture, id: 'postFollowUpCapture', type: 'postFollowUpCapture', stage: { batchSize: 5, isDisabled: true } },
      { ...capture, id: 'postContentProcessing', type: 'postContentProcessing', stage: { batchSize: 5 } },
    ]);
    expect(wrapper.text()).not.toContain('Collected by stages');
    expect(wrapper.find('a[href="/sources/source-1/pipelines"]').exists()).toBe(false);
    expect(wrapper.find('[aria-label="Collect Fashion"]').exists()).toBe(true);
    expect(wrapper.find('[aria-label^="How often"][aria-label$="is collected"]').exists()).toBe(true);
  });

  it('runs a configured manual stage without requiring an automatic schedule', async () => {
    const base = fixtureFetch();
    const fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const { pathname } = new URL(String(input), 'https://scfd.example.test');
      if (pathname === '/api/content-sources/overview')
        return Response.json({
          data: [
            {
              ...collected,
              status: 'idle',
              contentSourceStatus: 'active',
              nextPostFollowUpCaptureAt: undefined,
              sections: collected.sections.map((section) => ({
                ...section,
                isCollecting: false,
                postFollowUpCaptureType: 'postPreviewCapture',
                captureEvery: undefined,
              })),
            },
          ],
        });
      return base(input, init);
    });
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }), isOperator: true },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1' }),
    });
    await flushPromises();
    expect(wrapper.get('header[aria-label="Source"]').text()).toContain('Manual');
    const collect = wrapper.get('[data-source-strip] button[aria-label="Collect now"]');
    expect(collect.attributes('disabled')).toBeUndefined();
    await collect.trigger('click');
    await flushPromises();
    const run = fetch.mock.calls.find(
      ([input, init]) => String(input).endsWith('/api/runs') && init?.method === 'POST',
    );
    expect(JSON.parse(String(run?.[1]?.body))).toEqual({ pipelineId: 'pipeline-1', type: 'postPreviewCapture' });
  });

  it('shows an enabled stage schedule in the source header', async () => {
    const base = fixtureFetch();
    const { data: pipelines } = (await (await base('/api/pipelines')).json()) as {
      data: { schedules: ScheduleModel[] }[];
    };
    pipelines[0]!.schedules.push(
      {
        id: 'off',
        type: 'postPreviewCapture',
        modeType: 'interval',
        isEnabled: false,
        timeZone: 'UTC',
        nextDueAtUtc: '2026-11-10T12:05:00Z',
      },
      {
        id: 'on',
        type: 'postFollowUpCapture',
        modeType: 'interval',
        isEnabled: true,
        timeZone: 'UTC',
        nextDueAtUtc: '2026-11-10T12:20:00Z',
      },
    );
    const fetch: typeof globalThis.fetch = (input, init) =>
      new URL(String(input), 'https://scfd.example.test').pathname === '/api/pipelines'
        ? Promise.resolve(Response.json({ data: pipelines }))
        : base(input, init);
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1' }),
    });
    await vi.waitFor(() =>
      expect(wrapper.get('header[aria-label="Source"]').text()).toContain('next scheduled run 20 min'),
    );
  });

  it('opens a post on its own page with its revisions in words', async () => {
    mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(PostPanel, { contentSourceId: 'source-1', postId: 'post-1' }),
    });
    await flushPromises();
    const page = document.body.querySelector('[aria-label="Post"]');
    const capture = page?.querySelector('[aria-label="Capture"]');
    expect(capture?.textContent).toContain('Original post ID');
    expect(capture?.textContent).toContain('First seen');
    expect(capture?.querySelector('time[datetime="2026-11-10T08:11:00Z"]')?.textContent).toBe('3 h');
    expect(page?.textContent).toContain('Revision 2');
    expect(page?.textContent).toContain('the place changed');
    expect(page?.textContent).toContain('first collection');
  });
});

describe('post page and cards', () => {
  /** Mounts the page of the post with `postId` and returns the page's element. */
  async function openPost(postId: string) {
    mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(PostPanel, { contentSourceId: 'source-1', postId }),
    });
    await flushPromises();
    return document.body.querySelector('[aria-label="Post"]')!;
  }

  it('shows a post’s collected images on its page, one large and the rest beside it', async () => {
    const page = await openPost('post-1');
    const images = [...page.querySelectorAll('[data-post-images] img')].map((image) => image.getAttribute('src'));
    expect(images).toEqual([
      'https://www.afisha.uz/media/show-1.jpg',
      'https://www.afisha.uz/media/show-2.jpg',
      'https://www.afisha.uz/media/show-3.jpg',
    ]);
    expect(page.querySelector('[data-post-images] img')?.getAttribute('referrerpolicy')).toBe('no-referrer');
    expect(page.querySelector('[data-post-images] a')).toBeNull();
  });

  it('shows no image block for a post without images', async () => {
    const page = await openPost('post-2');
    expect(page.textContent).toContain('Revision 1');
    expect(page.querySelector('[data-post-images]')).toBeNull();
    expect(page.querySelector('img')).toBeNull();
  });

  it('keeps the saved gallery visible alongside optional capture issues', async () => {
    const base = fixtureFetch();
    const fetch: typeof globalThis.fetch = async (input, init) => {
      const response = await base(input, init);
      const path = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test').pathname;
      if (path !== '/api/content-sources/source-1/posts/query') return response;
      const body = (await response.json()) as { data: { items: { captureFlags?: string[] }[] } };
      body.data.items[0]!.captureFlags = [
        'source_warning:photos_incomplete',
        'source_warning:phone_reveal_required',
        'photo_copy_failed',
      ];
      return Response.json(body);
    };
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () => h(PostPanel, { contentSourceId: 'source-1', postId: 'post-1' }),
    });
    await flushPromises();

    expect(wrapper.findAll('[data-post-images] img')).toHaveLength(3);
    const issues = wrapper.get('[aria-label="Capture issues"]');
    expect(issues.text()).toContain('Gallery incomplete');
    expect(issues.text()).toContain('photo copy failed');
    expect(issues.text()).toContain('phone needs manual reveal');
    expect(issues.get('a').attributes('href')).toBe(wrapper.get('header a[target="_blank"]').attributes('href'));
  });

  it('opens the original from the top right, or says why it cannot', async () => {
    const live = await openPost('post-1');
    const link = live.querySelector('header a[target="_blank"]');
    expect(link?.textContent).toContain('Open the original');
    expect(link?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(live.querySelector('h1')?.textContent).toBe('Fashion Show Line 2026');
  });

  it('fills a post card with its first image, and gives a card without one a soft tile', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    const cards = wrapper.findAll('ul[aria-label="Posts"] > li');
    expect(cards).toHaveLength(2);
    expect(cards[0]!.text()).toContain('Youth Creativity Palace · Tashkent');
    expect(cards[0]!.get('[data-post-image]').attributes('src')).toBe('https://www.afisha.uz/media/show-1.jpg');
    expect(cards[1]!.find('img').exists()).toBe(false);
  });

  it('puts the title before carousel controls and keeps other slides usable after an image fails', async () => {
    const wrapper = mountConsole({
      options: {
        client: createScfdClient({ fetch: fixtureFetch() }),
        navigation: { href: () => '/posts/test', go: vi.fn() },
      },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    const [several, none] = wrapper.findAll('ul[aria-label="Posts"] > li');
    const focusStops = several!.findAll('a[href],button:not([disabled]),[tabindex="0"]');
    expect(focusStops.map((el) => el.attributes('aria-label') ?? el.text())).toEqual([
      'Fashion Show Line 2026',
      'Collected 3 hours ago',
      'Previous slide',
      'Next slide',
      'Open the original of Fashion Show Line 2026',
    ]);
    const sources = () => several!.findAll('[data-post-image]').map((image) => image.attributes('src'));
    expect(sources()).toEqual(['https://www.afisha.uz/media/show-1.jpg']);
    await several!.get('[data-post-card]').trigger('pointerenter');
    expect(sources()).toEqual(['https://www.afisha.uz/media/show-1.jpg', 'https://www.afisha.uz/media/show-2.jpg']);
    await several!.get('[data-post-image]').trigger('error');
    const firstSlide = several!.get('[aria-roledescription="slide"][aria-label="1 of 2"]');
    expect(firstSlide.find('[data-post-image]').exists()).toBe(false);
    expect(firstSlide.find('svg[role="img"][aria-label="Image unavailable"]').exists()).toBe(true);
    expect(several!.get('[data-post-image]').attributes('src')).toBe('https://www.afisha.uz/media/show-2.jpg');
    const track = several!.get('[aria-live]');
    expect(track.attributes('style')).toContain('translateX(-0%)');
    expect(several!.get('[role="img"][aria-label$="of 2"]').attributes('aria-label')).toBe('1 of 2');
    await several!.get('button[aria-label="Next slide"]').trigger('click');
    expect(track.attributes('style')).toContain('translateX(-100%)');
    expect(several!.get('[role="img"][aria-label$="of 2"]').attributes('aria-label')).toBe('2 of 2');
    await several!.get('button[aria-label="Previous slide"]').trigger('click');
    expect(track.attributes('style')).toContain('translateX(-0%)');
    expect(none!.find('button[aria-label="Next slide"]').exists()).toBe(false);
    expect(none!.find('[role="img"][aria-label$="of 2"]').exists()).toBe(false);
  });

  it('omits navigation and the image indicator on a one-image card', async () => {
    const base = fixtureFetch();
    const single = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
      const response = await base(input, init);
      const path = new URL(input instanceof Request ? input.url : String(input), 'https://scfd.example.test').pathname;
      if (path !== '/api/content-sources/source-1/posts/query') return response;
      const body = (await response.json()) as { data: { items: { imageUrl?: string; imageUrls?: string[] }[] } };
      body.data.items[0]!.imageUrls = [body.data.items[0]!.imageUrl!];
      return Response.json(body);
    });
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: single }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    const [card] = wrapper.findAll('ul[aria-label="Posts"] > li');
    expect(card!.findAll('[data-post-image]')).toHaveLength(1);
    expect(card!.find('button[aria-label="Previous slide"]').exists()).toBe(false);
    expect(card!.find('button[aria-label="Next slide"]').exists()).toBe(false);
    expect(card!.find('[role="img"][aria-label="1 of 1"]').exists()).toBe(false);
  });

  it('shows the collection age on raw cards whose source lacks a publication date', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    const cards = wrapper.findAll('ul[aria-label="Posts"] > li');
    expect(cards).toHaveLength(2);
    for (const card of cards) {
      expect(card.findAll('[data-post-age]').map((pill) => pill.attributes('data-post-age'))).toEqual(['collected']);
      expect(hasIcon(wrapper, card.get('[data-post-age="collected"] svg').element, ZoomIn)).toBe(true);
    }
    expect(cards[0]!.text()).not.toContain('21 Nov 2099');
  });

  it('filters by type without labeling raw cards by kind', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    const cardPills = () => wrapper.findAll('ul[aria-label="Posts"] > li [data-variant]').map((pill) => pill.text());
    expect(cardPills()).not.toContain('event');
    expect(cardPills()).not.toContain('article');
    const events = wrapper.get('[data-filter-option="event"]');
    // Every pill shows its label as text under a mouse and under touch alike, so no tooltip stands in for it.
    expect(events.text()).toContain('Event');
    expect(events.attributes('aria-pressed')).toBe('false');
    await events.trigger('click');
    await flushPromises();
    expect(wrapper.findAll('ul[aria-label="Posts"] > li')).toHaveLength(1);
    expect(cardPills().length).toBeGreaterThan(0);
    expect(cardPills()).not.toContain('event');
  });

  it('debounces search into the Posts query and renders the server count', async () => {
    const fetch = fixtureFetch();
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    const queries = () =>
      fetch.mock.calls
        .filter(([url]) => String(url).endsWith('/posts/query'))
        .map(([, init]) => JSON.parse(String(init?.body ?? '{}')) as ContentSourcePostQuery);
    const search = wrapper.get('input[aria-label="Search posts"]');
    await search.setValue('Fa');
    await search.setValue('Fashion');
    expect(queries()).toHaveLength(1);
    await vi.waitFor(() => expect(queries()).toHaveLength(2));
    expect(queries()[1]).toMatchObject({ search: 'Fashion', filters: {} });
    await flushPromises();
    expect(wrapper.findAll('ul[aria-label="Posts"] > li')).toHaveLength(1);
    expect(wrapper.get('[data-filter-summary-count]').text()).toContain('1 of 2');
  });

  it('orders the posts by the Posted, Collected and Deleted pills, and keeps the type filter across a sort change', async () => {
    const fetch = fixtureFetch();
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    const queries = () =>
      fetch.mock.calls
        .filter(([url]) => String(url).endsWith('/posts/query'))
        .map(([, init]) => JSON.parse(String(init?.body ?? '{}')) as ContentSourcePostQuery);
    await flushPromises();
    expect(queries().at(-1)).toMatchObject({ sortType: 'posted' });
    const sorts = wrapper.get('[role="group"][aria-label="Sort posts"]');
    expect(sorts.findAll('[data-filter-option]').map((pill) => pill.text())).toEqual([
      'Posted',
      'Collected',
      'Deleted',
    ]);
    await wrapper.get('[data-filter-option="event"]').trigger('click');
    await flushPromises();
    await sorts.get('[data-filter-option="deleted"]').trigger('click');
    await flushPromises();
    expect(queries().at(-1)).toMatchObject({ sortType: 'deleted', filters: { type: ['event'] } });
    await sorts.get('[data-filter-option="collected"]').trigger('click');
    await flushPromises();
    expect(queries().at(-1)).toMatchObject({ sortType: 'collected', filters: { type: ['event'] } });
  });

  it('starts continuation after Show more and keeps the page through an unchanged workspace refresh', async () => {
    const base = fixtureFetch();
    const queries: ContentSourcePostQuery[] = [];
    const fetch: typeof globalThis.fetch = async (input, init) => {
      const response = await base(input, init);
      if (!String(input).endsWith('/posts/query')) return response;
      const query = JSON.parse(String(init?.body ?? '{}')) as ContentSourcePostQuery;
      queries.push(query);
      const payload = await response.json();
      const seed = payload.data.items[0];
      const items = Array.from({ length: query.cursor ? 4 : 30 }, (_, index) => ({
        ...seed,
        postId: `page-${query.cursor ?? 'first'}-${index}`,
      }));
      return Response.json({
        data: { ...payload.data, matched: 34, total: 34, items, nextCursor: query.cursor ? null : 'next-page' },
      });
    };
    const source = shallowRef(collected as ContentSourceOverviewModel);
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: () => h(ContentSourcePostsTab, { source: source.value, view: 'cards' }),
    });
    await flushPromises();
    expect(wrapper.findAll('ul[aria-label="Posts"] > li')).toHaveLength(30);
    expect(queries).toHaveLength(1);
    await wrapper
      .findAll('button')
      .find((button) => button.text() === 'Show more')!
      .trigger('click');
    await flushPromises();
    expect(queries[1]?.cursor).toBe('next-page');
    expect(wrapper.text()).toContain('34 of 34 posts loaded');
    source.value = { ...source.value };
    await flushPromises();
    expect(queries).toHaveLength(2);
    expect(wrapper.text()).toContain('34 of 34 posts loaded');
    expect(continuationSize(0.1, 600, 30, 90)).toBe(30);
    expect(continuationSize(1.5, 600, 30, 90)).toBe(60);
    expect(continuationSize(6, 600, 30, 90)).toBe(90);
  });

  it('draws neutral, lower-case card pills and hides when SCFD first saw the post', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    for (const card of wrapper.findAll('ul[aria-label="Posts"] > li')) {
      const pills = card.findAll('[data-variant]');
      expect(pills.length).toBeGreaterThan(0);
      for (const pill of pills) {
        expect(pill.attributes('data-variant')).toBe(InertPillVariant.Frost);
        expect(pill.text()).toBe(pill.text().toLowerCase());
      }
      expect(card.text()).not.toContain('seen');
    }
  });

  it('puts an open-original button on a card with a link, and a disabled one on a card without', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'posts', view: 'cards' }),
    });
    await flushPromises();
    const [withLink, without] = wrapper.findAll('ul[aria-label="Posts"] > li');
    const open = withLink!.get('a[target="_blank"]');
    expect(open.attributes('href')).toBe('https://www.afisha.uz/ru/fashion/show');
    expect(open.attributes('rel')).toBe('noopener noreferrer');
    expect(without!.find('a[target="_blank"]').exists()).toBe(false);
    expect(without!.get('[role="img"]').attributes('aria-label')).toBe('No link to the original');
  });
});

describe('access and home', () => {
  it.each([
    { isOperator: true, list: 'Allowed' },
    { isOperator: false, list: 'Not allowed' },
  ])(
    'lists running and changing collections by the account’s role, not the scopes: %j',
    async ({ isOperator, list }) => {
      const wrapper = mountConsole({
        options: {
          client: createScfdClient({ fetch: fixtureFetch() }),
          isOperator,
          permissions: ['pipelines:read', 'pipelines:run', 'pipelines:manage'],
        },
        panels: () => h(AccessPanel),
      });
      await flushPromises();
      const words = wrapper.get(`[aria-label="${list}"]`).text();
      expect(words).toContain('Start and cancel collections');
      expect(words).toContain('Change which sections are collected and how often');
      expect(wrapper.text()).not.toContain('only what your permissions allow');
    },
  );

  it('names the session’s permissions in words, never scope names', async () => {
    const wrapper = mountConsole({
      options: {
        client: createScfdClient({ fetch: fixtureFetch() }),
        permissions: ['pipelines:read', 'posts:read'],
      },
      panels: () => h(AccessPanel),
    });
    await flushPromises();
    expect(wrapper.get('[aria-label="Allowed"]').text()).toContain('Read collected posts');
    expect(wrapper.get('[aria-label="Not allowed"]').text()).toContain('Start and cancel collections');
    expect(wrapper.text()).not.toMatch(/\w+:(read|run|manage)/);
    expect(wrapper.text().toLowerCase()).not.toContain('workspace');
    expect(wrapper.text().toLowerCase()).not.toContain('tenant');
  });

  it('reports the workspace health on the home page', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fixtureFetch() }) },
      panels: () => h(HomePanel),
    });
    await flushPromises();
    const health = wrapper.get('[aria-label="Health"]');
    expect(health.text()).toContain('Failed collections');
    expect(health.text()).toContain('Active subscriptions');
    expect(wrapper.get('[aria-label="Latest collections"]').text()).toContain('Afisha.uz · Fashion');
  });
});

/** One run of the fixture's Fashion pipeline, as the service lists it. */
function runOf(id: string, status: RunModel['status'], completionReason?: RunReasonType): RunModel {
  return {
    id,
    pipelineId: 'pipeline-1',
    type: 'capture',
    status,
    ...(completionReason ? { completionReasonType: completionReason } : {}),
    captured: 0,
    unchanged: 0,
    discovered: 0,
    failed: status === 'failed' ? 1 : 0,
    pages: 5,
    queuedAtUtc: '2026-11-10T08:00:00Z',
    // The server's `RunAttention` rule, whose answer every run carries.
    isAttentionNeeded:
      status === 'failed' ||
      status === 'interrupted' ||
      (status === 'partial' &&
        completionReason !== RunReasonType.PageLimit &&
        completionReason !== RunReasonType.ItemLimit),
  } as RunModel;
}

/** The fixture service with `runs` as the Fashion pipeline's runs; `pages` records each Runs page's query. */
function fetchWithRuns(runs: RunModel[], pages: URLSearchParams[] = []) {
  const base = fixtureFetch();
  const fetch: typeof globalThis.fetch = (input, init) =>
    new URL(String(input), 'https://scfd.example.test').pathname === '/api/runs'
      ? Promise.resolve(Response.json({ data: runs }))
      : base(input, init);
  return withContentSourceRuns(fetch, pages);
}

/** The number a Home health card shows under its label. */
function healthValue(wrapper: ReturnType<typeof mount>, label: string) {
  const card = wrapper.findAll('[aria-label="Health"] > div').find((item) => item.get('p').text() === label);
  return card?.get('h3').text();
}

/** Afisha's five-page collections end `partial` at their limit every time; only the other endings need attention. */
const mixedRuns = [
  runOf('run-failed', 'failed', RunReasonType.SourceOutcome),
  runOf('run-challenge', 'partial', RunReasonType.SourceOutcome),
  runOf('run-time-limit', 'partial', RunReasonType.TimeLimit),
  runOf('run-interrupted', 'interrupted'),
  runOf('run-page-limit', 'partial', RunReasonType.PageLimit),
  runOf('run-item-limit', 'partial', RunReasonType.ItemLimit),
  runOf('run-done', 'completed', 'exhausted'),
];

describe('runs that need attention', () => {
  it('continues Runs past its first page with the server page token and the total it counts', async () => {
    const runs = Array.from({ length: 31 }, (_, index) => runOf(`run-${index}`, 'completed', 'exhausted'));
    const pages: URLSearchParams[] = [];
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fetchWithRuns(runs, pages) }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    const rows = () => wrapper.get('table[aria-label="Runs"]').findAll('tbody tr[role="row"]');
    await flushPromises();
    expect(rows()).toHaveLength(30);
    expect(wrapper.get('[data-filter-summary-count] > span > span').text()).toBe('31 of 31');
    expect(pages.every((page) => page.get('pageSize') === '30' && !page.has('before'))).toBe(true);
    await button(wrapper, 'Show older runs')!.trigger('click');
    await flushPromises();
    expect(pages.filter((page) => page.has('pageToken')).map((page) => page.get('pageToken'))).toEqual(['30']);
    expect(rows()).toHaveLength(31);
    expect(button(wrapper, 'Show older runs')).toBeUndefined();
  });

  it('keeps the older runs through a console refresh of the same source', async () => {
    const runs = Array.from({ length: 31 }, (_, index) => runOf(`run-${index}`, 'completed', 'exhausted'));
    let session!: ScfdConsole;
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fetchWithRuns(runs) }) },
      panels: (current) => {
        session = current;
        return h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' });
      },
    });
    const rows = () => wrapper.get('table[aria-label="Runs"]').findAll('tbody tr[role="row"]');
    await flushPromises();
    await button(wrapper, 'Show older runs')!.trigger('click');
    await flushPromises();
    expect(rows()).toHaveLength(31);
    await session.refresh();
    await flushPromises();
    expect(rows()).toHaveLength(31);
  });

  it('counts a failed, interrupted or otherwise partial run, and not a normal stop at a page or item limit', () => {
    expect(mixedRuns.filter(isFailedRun).map((run) => run.id)).toEqual([
      'run-failed',
      'run-challenge',
      'run-time-limit',
      'run-interrupted',
    ]);
    expect(isFailedRun(runOf('run-bare', 'partial'))).toBe(true);
    expect(isFailedRun(runOf('run-queued', 'queued'))).toBe(false);
    // The server's word holds, whatever the status says.
    expect(isFailedRun({ ...runOf('run-flagged', 'completed'), isAttentionNeeded: true })).toBe(true);
  });

  it('shows the failed count on Home without the runs that stopped at a limit', async () => {
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fetchWithRuns(mixedRuns) }) },
      panels: () => h(HomePanel),
    });
    await flushPromises();
    expect(healthValue(wrapper, 'Failed collections')).toBe('4');
    expect(wrapper.get('[aria-label="Health"]').text()).toContain('not page or item limits');
  });

  it('shows no failure on Home when every run only stopped at a limit', async () => {
    const wrapper = mountConsole({
      options: {
        client: createScfdClient({
          fetch: fetchWithRuns([
            runOf('run-page-limit', 'partial', RunReasonType.PageLimit),
            runOf('run-done', 'completed'),
          ]),
        }),
      },
      panels: () => h(HomePanel),
    });
    await flushPromises();
    expect(healthValue(wrapper, 'Failed collections')).toBe('0');
  });

  it('shows a stand-in on the Runs chips until the server counts land, then upserts a changed run', async () => {
    const runs = [runOf('run-live', 'running'), ...mixedRuns];
    const pages: URLSearchParams[] = [];
    const served = fetchWithRuns(runs, pages);
    let release!: () => void;
    const held = new Promise<void>((resolve) => (release = resolve));
    const fetch: typeof globalThis.fetch = async (input, init) => {
      if (new URL(String(input), 'https://scfd.example.test').pathname === '/api/content-sources/source-1/runs')
        await held;
      return served(input, init);
    };
    let session!: ScfdConsole;
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: (current) => {
        session = current;
        return h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' });
      },
    });
    const chips = () =>
      wrapper
        .get('[aria-label="Filter runs"]')
        .findAll('button')
        .map((chip) => chip.attributes('aria-label'));
    const shown = () => wrapper.get('table[aria-label="Runs"]').text();
    await flushPromises();
    expect(chips()).toEqual(expect.arrayContaining(['All', 'Needs attention']));
    expect(wrapper.findAll('[aria-label="Filter runs"] [data-count-stand-in]')).toHaveLength(2);
    release();
    await flushPromises();
    expect(chips()).toEqual(expect.arrayContaining(['All 8', 'Needs attention 4']));
    expect(wrapper.find('[data-count-stand-in]').exists()).toBe(false);
    expect(shown()).toContain(statusWords('running'));
    const heads = pages.length;
    runs[0] = runOf('run-live', 'failed', RunReasonType.SourceOutcome);
    await session.refresh();
    await flushPromises();
    expect(pages.length).toBeGreaterThan(heads);
    expect(pages.at(-1)?.has('pageToken')).toBe(false);
    expect(shown()).not.toContain(statusWords('running'));
    expect(chips()).toContain('Needs attention 5');
    expect(wrapper.get('table[aria-label="Runs"]').findAll('tbody tr[role="row"]')).toHaveLength(8);
  });

  it('keeps a page-limit run out of the Runs "Needs attention" chip and lists a failed run in it', async () => {
    const pages: URLSearchParams[] = [];
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fetchWithRuns(mixedRuns, pages) }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    await flushPromises();
    const chips = wrapper
      .get('[aria-label="Filter runs"]')
      .findAll('button')
      .map((chip) => chip.attributes('aria-label'));
    expect(chips).toContain('All 7');
    expect(chips).toContain('Needs attention 4');
    const rows = () => wrapper.get('table[aria-label="Runs"]').findAll('tbody tr[role="row"]');
    expect(rows()).toHaveLength(7);
    await wrapper.get('[aria-label="Filter runs"] button[aria-label="Needs attention 4"]').trigger('click');
    await flushPromises();
    expect(pages.at(-1)?.get('isAttentionNeeded')).toBe('true');
    expect(rows()).toHaveLength(4);
    const shown = rows()
      .map((row) => row.text())
      .join(' ');
    expect(shown).toContain('failed');
    expect(shown).not.toContain('page limit');
  });

  it('counts the runs a chip matches against all of them in the Runs summary, and clears back to All', async () => {
    const pages: URLSearchParams[] = [];
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch: fetchWithRuns(mixedRuns, pages) }) },
      panels: () => h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' }),
    });
    await flushPromises();
    const count = () => wrapper.get('[data-filter-summary-count] > span > span').text();
    const clear = () => wrapper.get('[data-filter-summary-clear]');
    expect(count()).toBe('7 of 7');
    expect(clear().attributes('disabled')).toBeDefined();
    expect(wrapper.find('[data-filter-summary] [data-filter-summary-filters]').exists()).toBe(false);
    await wrapper.get('[aria-label="Filter runs"] button[aria-label="Needs attention 4"]').trigger('click');
    await flushPromises();
    expect(count()).toBe('4 of 7');
    await clear().trigger('click');
    await flushPromises();
    expect(pages.at(-1)?.has('isAttentionNeeded')).toBe(false);
    expect(count()).toBe('7 of 7');
    expect(clear().attributes('disabled')).toBeDefined();
  });
});

describe('stopping a source', () => {
  it("cancels every queued and running run of the source's pipelines through the client", async () => {
    const runs = [runOf('run-a', 'running'), runOf('run-b', 'queued'), runOf('run-c', 'completed', 'exhausted')];
    const cancelled: string[] = [];
    const fetch: typeof globalThis.fetch = (input, init) => {
      const url = new URL(String(input), 'https://scfd.example.test');
      const cancel = /^\/api\/runs\/([^/]+)\/cancel$/.exec(url.pathname);
      if (cancel && init?.method === 'POST') {
        const id = decodeURIComponent(cancel[1]!);
        cancelled.push(id);
        return Promise.resolve(Response.json({ data: { ...runOf(id, 'cancelled') } }));
      }
      return fetchWithRuns(runs)(input, init);
    };
    let session!: ScfdConsole;
    mountConsole({
      options: { client: createScfdClient({ fetch }) },
      panels: (current) => {
        session = current;
        return h(ContentSourcePanel, { contentSourceId: 'source-1', tab: 'runs' });
      },
    });
    await flushPromises();
    expect(session.runs.value.map((run) => run.id)).toEqual(expect.arrayContaining(['run-a', 'run-b', 'run-c']));

    const stopped = await session.stopContentSourceRuns('source-1');
    await flushPromises();
    expect(stopped).toBe(true);
    expect(cancelled).toEqual(['run-a', 'run-b']);
    expect(await session.stopContentSourceRuns('source-9')).toBe(false);
  });
});

describe('quiet actions and watched runs', () => {
  /** A session over the fixture whose Fashion runs are `listed`; a start queues `run-new`, unless it is refused. */
  function mountWatched(options: { refuse?: boolean; refusedWith?: string } = {}) {
    let listed: RunModel[] = [];
    const base = fetchWithRuns([]);
    const fetch: typeof globalThis.fetch = (input, init) => {
      const url = new URL(String(input), 'https://scfd.example.test');
      if (url.pathname === '/api/runs' && init?.method === 'POST')
        return Promise.resolve(
          options.refusedWith
            ? Response.json({ title: options.refusedWith, status: 409 }, { status: 409 })
            : options.refuse
              ? Response.json({ title: 'Unavailable', status: 503 }, { status: 503 })
              : Response.json({ data: runOf('run-new', 'queued') }),
        );
      if (url.pathname === '/api/runs') return Promise.resolve(Response.json({ data: listed }));
      return base(input, init);
    };
    const feedback = createFeedbackBus();
    const notices = vi.fn();
    feedback.subscribe(notices);
    let session!: ScfdConsole;
    mountConsole({
      options: { client: createScfdClient({ fetch }), feedback, isOperator: true, refreshIntervalMs: 60000 },
      panels: (current) => {
        session = current;
        return h('div');
      },
    });
    return {
      notices,
      session: () => session,
      list: (runs: RunModel[]) => (listed = runs),
    };
  }

  it('sends no success notice and no failure notice for a quiet action', async () => {
    const { notices, session } = mountWatched();
    await flushPromises();
    expect(await session().collectNow('source-1', { quiet: true })).toBe(true);
    await flushPromises();
    expect(notices).not.toHaveBeenCalled();
    expect(session().notice.value).toBeNull();

    const refused = mountWatched({ refuse: true });
    await flushPromises();
    expect(await refused.session().collectNow('source-1', { quiet: true })).toBe(false);
    await flushPromises();
    expect(refused.notices).not.toHaveBeenCalled();
    expect(refused.session().failure.value).toBeNull();
    expect(await refused.session().collectNow('source-1')).toBe(false);
    expect(refused.notices).toHaveBeenCalledWith(expect.objectContaining({ tone: NoticeTone.Danger }));
  });

  it('hands a run’s 409 message to the caller and to the failure notice, not a general one', async () => {
    const title = 'This host has not loaded the package of the source.';
    const { notices, session } = mountWatched({ refusedWith: title });
    await flushPromises();
    const onFailure = vi.fn();
    expect(await session().collectNow('source-1', { quiet: true, onFailure })).toBe(false);
    expect(onFailure).toHaveBeenCalledWith(title);
    expect(await session().collectNow('source-1')).toBe(false);
    expect(notices).toHaveBeenCalledWith(expect.objectContaining({ tone: NoticeTone.Danger, title }));
  });

  it('reports a started run that later fails once, by the source name', async () => {
    const { notices, session, list } = mountWatched();
    await flushPromises();
    await session().collectNow('source-1', { quiet: true });
    list([runOf('run-new', 'running')]);
    await session().refresh();
    expect(notices).not.toHaveBeenCalled();

    list([{ ...runOf('run-new', 'failed'), message: 'the site refused the request' }]);
    await session().refresh();
    await session().refresh();
    expect(notices).toHaveBeenCalledTimes(1);
    expect(notices).toHaveBeenCalledWith(
      expect.objectContaining({
        tone: NoticeTone.Danger,
        title: 'Afisha.uz collection failed',
        description: 'The site refused the request.',
      }),
    );
  });

  it('forgets a started run that ends cancelled or completed without a notice', async () => {
    for (const status of ['cancelled', 'completed'] as const) {
      const { notices, session, list } = mountWatched();
      await flushPromises();
      await session().collectNow('source-1', { quiet: true });
      list([runOf('run-new', status)]);
      await session().refresh();
      list([runOf('run-new', 'failed')]);
      await session().refresh();
      expect(notices).not.toHaveBeenCalled();
    }
  });
});

describe('subscribers and connecting', () => {
  /** A connected session whose subscribers read answers as `listed`; `registered` records every registration. */
  async function mountSubscribers(listed: () => Response | Promise<Response> = () => Response.json({ data: [] })) {
    const registered: { slug: string; name: string }[] = [];
    const base = fixtureFetch();
    const fetch: typeof globalThis.fetch = async (input, init) => {
      if (new URL(String(input), 'https://scfd.example.test').pathname !== '/api/tenants') return base(input, init);
      if (init?.method !== 'POST') return listed();
      const body = JSON.parse(String(init.body)) as { slug: string; name: string };
      registered.push(body);
      return Response.json({ data: { id: `tenant-${registered.length}`, ...body } });
    };
    let session!: ScfdConsole;
    const wrapper = mountConsole({
      options: { client: createScfdClient({ fetch }), refreshIntervalMs: 60000 },
      panels: (current) => {
        session = current;
        return h(ContentSourcesGallery, { view: 'rows' });
      },
    });
    await flushPromises();
    return { wrapper, registered, session: () => session };
  }

  it('registers a subscriber under a slug made from its name, keeping the name as typed', async () => {
    const { registered, session } = await mountSubscribers();
    const long = `${'a'.repeat(62)} b`;
    for (const name of ['Ocharo  Events!', 'O‘zbekiston Rassomlari', 'Café Ünal', long])
      expect(await session().registerTenant(name)).toBe(true);
    expect(registered.map((row) => row.slug)).toEqual([
      'ocharo-events',
      'ozbekiston-rassomlari',
      'cafe-unal',
      'a'.repeat(62),
    ]);
    expect(registered[0]!.name).toBe('Ocharo  Events!');
  });

  it('asks for a name with Latin letters or digits instead of sending an empty slug', async () => {
    const { registered, session } = await mountSubscribers();
    expect(await session().registerTenant('Выставка')).toBe(false);
    expect(registered).toEqual([]);
    expect(session().failure.value).toBe('Use a name with Latin letters or digits.');
  });

  it('marks a failed subscribers read and reads them again on the next refresh', async () => {
    let answers = false;
    const { session } = await mountSubscribers(() =>
      answers
        ? Response.json({ data: [{ id: 't1', slug: 'events', name: 'Events', status: 'active' }] })
        : Response.json({ title: 'Down', status: 500 }, { status: 500 }),
    );
    expect(session().tenantState.value).toBe('unavailable');
    expect(session().tenants.value).toEqual([]);
    answers = true;
    await session().refresh();
    expect(session().tenantState.value).toBe('ready');
    expect(session().tenants.value.map((tenant) => tenant.name)).toEqual(['Events']);
  });

  it('connects while the subscribers read hangs', async () => {
    const { wrapper } = await mountSubscribers(() => new Promise<Response>(() => {}));
    expect(button(wrapper, 'Disconnect')).toBeDefined();
    expect(wrapper.text()).not.toContain('Connect to SCFD');
  });

  it('gives up on a sources read that hangs while connecting, instead of connecting forever', async () => {
    const limit = new AbortController();
    const timeout = vi.spyOn(AbortSignal, 'timeout').mockReturnValue(limit.signal);
    const fetch: typeof globalThis.fetch = (_input, init) =>
      new Promise((_resolve, reject) => init?.signal?.addEventListener('abort', () => reject(init.signal!.reason)));
    let session!: ScfdConsole;
    // The provider shows its slot while connecting too, so the session is read before it connects.
    wrappers.push(
      mount(ScfdConsoleProvider, {
        props: { client: createScfdClient({ fetch }) },
        slots: {
          default: (slot: { session: ScfdConsole }) => {
            session = slot.session;
            return h('div');
          },
        },
      }),
    );
    await flushPromises();
    expect(session.connecting.value).toBe(true);
    limit.abort(new DOMException('Timed out', 'TimeoutError'));
    await flushPromises();
    expect(session.connecting.value).toBe(false);
    expect(session.connectFailed.value).toBe(true);
    timeout.mockRestore();
  });
});
