import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import ScfdConsoleProvider from '../src/admin/scfdConsole/ScfdConsoleProvider.vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import { createScfdClient } from '../src/kit';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => wrappers.splice(0).forEach((wrapper) => wrapper.unmount()));

async function fixture(legacy = false) {
  const fail = new Set<string>();
  let state = 'active';
  const fetch = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const request = input instanceof Request ? input : null;
    const path = new URL(request?.url ?? String(input), 'https://example.test').pathname;
    const method = init?.method ?? request?.method ?? 'GET';
    if (fail.has(path)) return Response.json({ title: 'Temporarily unavailable' }, { status: 503 });
    if (method === 'PUT' && path === '/api/post-sources/source') {
      state = JSON.parse(String(init?.body)).isPaused ? 'paused' : 'active';
      return Response.json({ data: { id: 'source', status: state } });
    }
    if (method === 'POST' && path === '/api/runs')
      return Response.json({ data: { id: 'new-run', status: 'queued', queuedAtUtc: '2026-11-17T00:00:00Z' } });
    const source = {
      id: 'source',
      status: state,
      permission: 'open',
      key: 'example_test',
      type: 'web',
      url: 'https://example.test/',
      readMethod: 'page',
    };
    const data =
      path === '/api/post-sources'
        ? [source]
        : path === '/api/pipelines'
          ? [
              { id: 'pipeline', postSourceId: 'source', status: 'active', scope: {}, schedules: [] },
              { id: 'paused', postSourceId: 'source', status: 'paused', scope: {}, schedules: [] },
            ]
          : path === '/api/post-sources/overview'
            ? [
                {
                  postSourceId: 'source',
                  name: 'Example',
                  key: 'example_test',
                  type: 'web',
                  url: 'https://example.test/',
                  readMethod: 'page',
                  ...(legacy ? {} : { postSourceStatus: state }),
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
                  postSourceId: 'source',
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
  return { session, fail, fetch };
}

describe('source session recovery and master control', () => {
  it('retains successful list and runs snapshots during failures and recovers on retry', async () => {
    const { session, fail } = await fixture();
    fail.add('/api/post-sources');
    fail.add('/api/post-sources/overview');
    fail.add('/api/runs');
    await session.refresh();
    expect(session.postSourceListState.value).toBe('stale');
    expect(session.overviewState.value).toBe('stale');
    expect(session.postSources.value).toHaveLength(1);
    expect(session.overviews.value).toHaveLength(1);
    expect(session.runStateOf('pipeline')).toBe('stale');
    expect(session.runsOf('pipeline')[0]?.id).toBe('run');
    fail.clear();
    await session.retryRuns(['pipeline']);
    expect(session.runStateOf('pipeline')).toBe('ready');
    await session.refresh();
    expect(session.postSourceListState.value).toBe('ready');
    expect(session.overviewState.value).toBe('ready');
  });

  it('can retry capability failure without discarding its last usable metadata', async () => {
    const { session, fail } = await fixture();
    fail.add('/api/post-sources/source/capabilities');
    await session.retryCapabilities('source');
    expect(session.capabilityErrors.value['source']).toBeTruthy();
    expect(session.capabilities.value['source']?.configuration.readinessType).toBe('ready');
    fail.clear();
    await session.retryCapabilities('source');
    expect(session.capabilityErrors.value['source']).toBe('');
  });

  it('changes the source gate in one write without altering individually paused sections', async () => {
    const { session, fetch } = await fixture();
    expect(await session.setPostSourcePaused('source', true)).toBe(true);
    expect(session.postSourceOf('source')?.status).toBe('paused');
    expect(await session.collectNow('source')).toBe(false);
    expect(await session.setPostSourcePaused('source', false)).toBe(true);
    expect(session.pipelineOf('paused')?.status).toBe('paused');
    const writes = fetch.mock.calls.filter(([, init]) => init?.method === 'PUT' || init?.method === 'POST');
    expect(writes.map(([url]) => new URL(String(url), 'https://example.test').pathname)).toEqual([
      '/api/post-sources/source',
      '/api/post-sources/source',
    ]);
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

  it('keeps a completed source pause visible when only the overview refresh fails', async () => {
    const { session, fail } = await fixture();
    fail.add('/api/post-sources/overview');
    expect(await session.setPostSourcePaused('source', true)).toBe(true);
    expect(session.overviewState.value).toBe('stale');
    expect(session.overviewOf('source')?.postSourceStatus).toBe('paused');
    expect(session.overviewOf('source')?.permission).toBe('open');
    expect(session.overviewOf('source')?.sections).toHaveLength(2);
  });

  it('does not submit a master pause to an older server, including after a failed overview refresh', async () => {
    const { session, fail, fetch } = await fixture(true);
    expect(await session.setPostSourcePaused('source', true)).toBe(false);
    fail.add('/api/post-sources/overview');
    await session.refresh();
    expect(await session.setPostSourcePaused('source', true)).toBe(false);
    expect(session.failure.value).toContain('unavailable on this server version');
    expect(fetch.mock.calls.filter(([, init]) => init?.method === 'PUT')).toHaveLength(0);
  });
});
