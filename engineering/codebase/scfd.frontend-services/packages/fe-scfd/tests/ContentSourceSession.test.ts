import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import { createScfdClient } from '../src/kit';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => wrappers.splice(0).forEach((wrapper) => wrapper.unmount()));

async function fixture() {
  const fail = new Set<string>();
  let state = 'active';
  const fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = input instanceof Request ? input : null;
    const path = new URL(request?.url ?? String(input), 'https://example.test').pathname;
    const method = init?.method ?? request?.method ?? 'GET';
    if (fail.has(path)) return Response.json({ title: 'Temporarily unavailable' }, { status: 503 });
    if (method === 'POST' && path === '/api/runs')
      return Response.json({ data: { id: 'new-run', status: 'queued', queuedAtUtc: '2026-11-17T00:00:00Z' } });
    const source = {
      id: 'source',
      status: state,
      key: 'example_test',
      platformInstanceType: 'other',
      url: 'https://example.test/',
      readMethod: 'page',
    };
    const data =
      path === '/api/content-sources'
        ? [source]
        : path === '/api/pipelines'
          ? [
              { id: 'pipeline', contentSourceId: 'source', status: 'active', scope: {}, schedules: [] },
              { id: 'paused', contentSourceId: 'source', status: 'paused', scope: {}, schedules: [] },
            ]
          : path === '/api/content-sources/overview'
            ? [
                {
                  contentSourceId: 'source',
                  isAvailable: true,
                  name: 'Example',
                  key: 'example_test',
                  platformInstanceType: 'other',
                  url: 'https://example.test/',
                  readMethod: 'page',
                  contentSourceStatus: state,
                  status: 'healthy',
                  newPostsDaily: [],
                  health: {},
                  sections: [
                    {
                      pipelineId: 'pipeline',
                      isCollecting: false,
                      isPaused: false,
                      postFollowUpCaptureType: 'postPreviewCapture',
                    },
                    { pipelineId: 'paused', isCollecting: false, isPaused: true },
                  ],
                },
              ]
            : path.endsWith('/capabilities')
              ? {
                  contentSourceId: 'source',
                  workTypes: ['postPreviewCapture'],
                  configuration: { displayName: 'Example', readinessType: 'ready', scopeSchema: {} },
                }
              : path === '/api/runs'
                ? [{ id: 'run', pipelineId: 'pipeline', status: 'completed', queuedAtUtc: '2026-11-17T00:00:00Z' }]
                : [];
    return Response.json({ data });
  });
  let session!: ScfdConsole;
  const wrapper = mount(ScfdConsoleProvider, {
    props: { client: createScfdClient({ fetch }), refreshIntervalMs: 60_000 },
    slots: {
      default: (props: { session: ScfdConsole }) => {
        session = props.session;
        return [];
      },
    },
  });
  wrappers.push(wrapper);
  await flushPromises();
  await session.refresh();
  const takeDown = () => {
    state = 'unavailable';
  };
  return { session, fail, fetch, takeDown };
}

describe('source session recovery', () => {
  it('retains successful list and runs snapshots during failures and recovers on retry', async () => {
    const { session, fail } = await fixture();
    fail.add('/api/content-sources');
    fail.add('/api/content-sources/overview');
    fail.add('/api/runs');
    await session.refresh();
    expect(session.contentSourceListState.value).toBe('stale');
    expect(session.overviewState.value).toBe('stale');
    expect(session.contentSources.value).toHaveLength(1);
    expect(session.overviews.value).toHaveLength(1);
    expect(session.runsState.value).toBe('stale');
    expect(session.runsOf('pipeline')[0]?.id).toBe('run');
    fail.clear();
    await session.retryRuns();
    expect(session.runsState.value).toBe('ready');
    await session.refresh();
    expect(session.contentSourceListState.value).toBe('ready');
    expect(session.overviewState.value).toBe('ready');
  });

  it('can retry capability failure without discarding its last usable metadata', async () => {
    const { session, fail } = await fixture();
    session.openCapabilities('source');
    await flushPromises();
    fail.add('/api/content-sources/source/capabilities');
    await session.retryCapabilities('source');
    expect(session.capabilityErrors.value['source']).toBeTruthy();
    expect(session.capabilities.value['source']?.configuration.readinessType).toBe('ready');
    fail.clear();
    await session.retryCapabilities('source');
    expect(session.capabilityErrors.value['source']).toBe('');
  });

  it('refuses to collect a source that does not answer, leaving individually paused sections alone', async () => {
    const { session, fetch, takeDown } = await fixture();
    takeDown();
    await session.refresh();
    expect(await session.collectNow('source')).toBe(false);
    expect(session.pipelineOf('paused')?.status).toBe('paused');
    expect(fetch.mock.calls.filter(([, init]) => init?.method === 'PUT' || init?.method === 'POST')).toHaveLength(0);
  });

  it('queues a manual staged section using its configured kind without requiring an automatic schedule', async () => {
    const { session, fetch } = await fixture();
    expect(await session.collectNow('source')).toBe(true);
    const writes = fetch.mock.calls.filter(([, init]) => init?.method === 'POST');
    expect(writes).toHaveLength(1);
    expect(JSON.parse(String(writes[0]![1]?.body))).toMatchObject({
      pipelineId: 'pipeline',
      type: 'postPreviewCapture',
    });
  });

  it('keeps a source that went down on the server visible when only the overview refresh fails', async () => {
    const { session, fail, takeDown } = await fixture();
    takeDown();
    fail.add('/api/content-sources/overview');
    await session.refresh();
    expect(session.overviewState.value).toBe('stale');
    expect(session.overviewOf('source')?.contentSourceStatus).toBe('unavailable');
    expect(session.overviewOf('source')?.sections).toHaveLength(2);
  });
});
