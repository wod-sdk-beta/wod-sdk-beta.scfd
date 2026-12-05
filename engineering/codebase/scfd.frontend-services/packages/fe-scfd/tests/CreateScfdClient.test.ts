import { describe, expect, it, vi } from 'vitest';
import { createScfdClient } from '../src/kit';

describe('SCFD console client', () => {
  it('addresses the API from the origin root, so a nested console page reaches it', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: [] }));
    const api = createScfdClient({ fetch });
    await api.listTenants();
    await api.listRuns('pipeline');
    await api.listPosts();
    await api.listSubscriptions();
    await api.getPostSourceCapabilities('source');
    for (const [url] of fetch.mock.calls)
      expect(new URL(String(url), 'https://console.example/pipelines/one').pathname).toMatch(/^\/api\//);
  });
  it('reads and writes the Sources area on the contract routes, from the origin root', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async (input) => {
      const path = new URL(String(input), 'https://console.example/sources/one/posts').pathname;
      return Response.json({
        data:
          path === '/api/post-sources/overview'
            ? [{ postSourceId: 's', name: 'Afisha.uz', state: 'idle', newPostsDaily: [], sections: [], health: {} }]
            : path === '/api/post-sources/s/posts'
              ? [{ postId: 'p', kind: 'event' }]
              : path.endsWith('/revisions') || path === '/api/post-publishers'
                ? []
                : { id: 'x', links: [] },
      });
    });
    const api = createScfdClient({ fetch });
    expect((await api.listPostSourceOverview()).ok).toBe(true);
    expect((await api.listPostPublishers()).ok).toBe(true);
    expect((await api.listPostSourcePosts('s')).ok).toBe(true);
    expect((await api.listPostRevisions('p')).ok).toBe(true);
    expect((await api.getPost('p')).ok).toBe(true);
    await api.createPostPublisher({ key: 'afisha', name: 'Afisha' });
    await api.updatePostSource('s', { postPublisherId: 'g' });
    await api.setPostSourceReading('s', { minDelayMs: 5000 });
    const calls = fetch.mock.calls.map(([url, init]) => {
      const address = new URL(String(url), 'https://console.example/sources/one/posts');
      return `${init?.method ?? 'GET'} ${address.pathname}${address.search}`;
    });
    expect(calls).toEqual([
      'GET /api/post-sources/overview',
      'GET /api/post-publishers',
      'GET /api/post-sources/s/posts?limit=200',
      'GET /api/posts/p/revisions',
      'GET /api/posts/p',
      'POST /api/post-publishers',
      'PUT /api/post-sources/s',
      'PUT /api/post-sources/s/reading',
    ]);
    expect(JSON.parse(String(fetch.mock.calls[5]?.[1]?.body))).toEqual({
      key: 'afisha',
      name: 'Afisha',
      description: null,
    });
    expect(JSON.parse(String(fetch.mock.calls[6]?.[1]?.body))).toEqual({ postPublisherId: 'g' });
  });

  describe('shape guards on the fields the console reads', () => {
    const answering = (data: unknown) => createScfdClient({ fetch: async () => Response.json({ data }) });
    const post = { id: 'p', links: [] };
    const pipeline = { id: 'pl', scope: { parameters: {} }, schedules: [] };
    const run = { id: 'r', status: 'queued', queuedAtUtc: '2026-11-30T00:00:00Z' };
    const isProtocol = (result: { ok: boolean; failure?: { code?: string } }) =>
      !result.ok && result.failure?.code === 'protocol';

    it('passes a post with its links and fails one without them', async () => {
      expect((await answering(post).getPost('p')).ok).toBe(true);
      expect((await answering([post]).listPosts()).ok).toBe(true);
      for (const bad of [{ id: 'p' }, { id: 'p', links: 'x' }]) {
        expect(isProtocol(await answering(bad).getPost('p'))).toBe(true);
        expect(isProtocol(await answering([bad]).listPosts())).toBe(true);
      }
    });

    it('passes a pipeline with its scope and schedules and fails one without them', async () => {
      expect((await answering(pipeline).setPipelinePaused('pl', true)).ok).toBe(true);
      for (const bad of [
        { ...pipeline, scope: undefined },
        { ...pipeline, scope: null },
        { ...pipeline, scope: [] },
        { ...pipeline, schedules: undefined },
        { ...pipeline, schedules: {} },
      ]) {
        const api = answering(bad);
        expect(isProtocol(await api.setPipelinePaused('pl', true))).toBe(true);
        expect(isProtocol(await api.declarePipeline({}))).toBe(true);
        expect(isProtocol(await api.updatePipeline('pl', { scope: { parameters: {} }, schedules: [] }))).toBe(true);
      }
    });

    it('passes a run with its id, status and queued time and fails one without them', async () => {
      expect((await answering([run]).listRuns('pl')).ok).toBe(true);
      expect((await answering(run).startRun('pl')).ok).toBe(true);
      for (const bad of [
        { ...run, id: 7 },
        { ...run, status: undefined },
        { ...run, queuedAtUtc: null },
      ]) {
        const api = answering(bad);
        expect(isProtocol(await answering([bad]).listRuns('pl'))).toBe(true);
        expect(isProtocol(await api.startRun('pl'))).toBe(true);
        expect(isProtocol(await api.cancelRun('r'))).toBe(true);
        expect(isProtocol(await api.pipelineStages!.run('r'))).toBe(true);
      }
    });
  });

  describe('source catalog', () => {
    /** A catalog entry as the service answers it. */
    const entry = {
      key: 'ocharo.afisha',
      catalog: 'ocharo',
      name: 'Afisha',
      description: null,
      kind: 'events',
      hosts: [{ family: 'site', handle: 'www.afisha.uz' }],
      channels: 4,
      state: 'new',
      changedAtUtc: null,
      changedBy: null,
      postSources: [],
    };

    it('reads the catalog from its route at the origin root', async () => {
      const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: [entry] }));
      const result = await createScfdClient({ fetch }).listPostSourceCatalog();
      expect(result.ok && result.value).toEqual([entry]);
      const [url, init] = fetch.mock.calls[0]!;
      const address = new URL(String(url), 'https://console.example/available');
      expect(`${init?.method ?? 'GET'} ${address.pathname}${address.search}`).toBe('GET /api/post-sources/catalog');
    });

    it('rejects a catalog entry without its state or its sources', async () => {
      for (const bad of [
        { ...entry, state: 'maybe' },
        { ...entry, postSources: undefined },
        { ...entry, key: 7 },
      ]) {
        const api = createScfdClient({ fetch: async () => Response.json({ data: [bad] }) });
        expect((await api.listPostSourceCatalog()).ok).toBe(false);
      }
      const notAList = createScfdClient({ fetch: async () => Response.json({ data: entry }) });
      expect((await notAList.listPostSourceCatalog()).ok).toBe(false);
    });

    it('switches one entry with its key in the path and the choice in the body', async () => {
      const turnedOn = { ...entry, state: 'on', postSources: [{ postSourceId: 's', name: 'Afisha.uz' }] };
      const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: turnedOn }));
      const api = createScfdClient({ fetch });
      const result = await api.setCatalogPostSourceTurnedOn('marketplace.olx_uz', true);
      expect(result.ok && result.value.state).toBe('on');
      await api.setCatalogPostSourceTurnedOn('marketplace.olx_uz', false);
      const [url, init] = fetch.mock.calls[0]!;
      const address = new URL(String(url), 'https://console.example/available');
      expect(`${init?.method} ${address.pathname}`).toBe('PUT /api/post-sources/catalog/marketplace.olx_uz');
      expect(JSON.parse(String(init?.body))).toEqual({ turnedOn: true });
      expect(JSON.parse(String(fetch.mock.calls[1]?.[1]?.body))).toEqual({ turnedOn: false });
    });

    it('escapes a key that is not path-safe', async () => {
      const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: entry }));
      await createScfdClient({ fetch }).setCatalogPostSourceTurnedOn('odd key/1', true);
      expect(String(fetch.mock.calls[0]?.[0])).toContain('/api/post-sources/catalog/odd%20key%2F1');
    });

    it('rejects a switch answer that is not an entry', async () => {
      const api = createScfdClient({ fetch: async () => Response.json({ data: { key: 'ocharo.afisha' } }) });
      expect((await api.setCatalogPostSourceTurnedOn('ocharo.afisha', true)).ok).toBe(false);
    });

    it.each([
      [404, 'Unknown source'],
      [403, 'Operators only'],
      [409, 'Setting up Afisha failed: the source is missing'],
    ])('maps a %s answer to a failure that carries its status and the service’s reason', async (status, title) => {
      const api = createScfdClient({ fetch: async () => Response.json({ title }, { status }) });
      const result = await api.setCatalogPostSourceTurnedOn('ocharo.afisha', true);
      expect(result.ok).toBe(false);
      if (result.ok) return;
      expect(result.failure.status).toBe(status);
      expect(result.failure.problem?.['title']).toBe(title);
    });

    it('maps a refused catalog read to a failure', async () => {
      const api = createScfdClient({ fetch: async () => Response.json({ title: 'Forbidden' }, { status: 403 }) });
      const result = await api.listPostSourceCatalog();
      expect(!result.ok && result.failure.status).toBe(403);
    });
  });

  it('rejects an overview row without its health', async () => {
    const api = createScfdClient({
      fetch: async () =>
        Response.json({ data: [{ postSourceId: 's', name: 'n', state: 'idle', newPostsDaily: [], sections: [] }] }),
    });
    expect((await api.listPostSourceOverview()).ok).toBe(false);
  });

  it('requests processing evidence for one source and preserves a read of every source', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: [] }));
    const api = createScfdClient({ fetch });
    expect((await api.listPostProcessing?.('p', new AbortController().signal, 's'))?.ok).toBe(true);
    expect((await api.listPostProcessing?.('p'))?.ok).toBe(true);
    const requests = fetch.mock.calls.map(([url]) => new URL(String(url), 'https://console.example/source/post'));
    expect(requests.map((url) => url.pathname)).toEqual(['/api/posts/p/processing', '/api/posts/p/processing']);
    expect(requests.map((url) => Object.fromEntries(url.searchParams))).toEqual([
      { postSourceId: 's', limit: '50' },
      { limit: '50' },
    ]);
  });

  it('reads safe runtime capabilities and rejects malformed discovery', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () =>
      Response.json({
        data: {
          postSourceId: 'source',
          workKinds: ['capture'],
          configuration: { displayName: 'External adapter', readiness: 'ready', scopeSchema: {} },
        },
      }),
    );
    const api = createScfdClient({ fetch });
    expect((await api.getPostSourceCapabilities('source')).ok).toBe(true);
    expect(String(fetch.mock.calls[0]?.[0])).toContain('api/post-sources/source/capabilities');
    const malformed = createScfdClient({ fetch: async () => Response.json({ data: { postSourceId: 'source' } }) });
    expect((await malformed.getPostSourceCapabilities('source')).ok).toBe(false);
  });
  it('updates one pipeline with a complete saved target and schedule body', async () => {
    const fetch = vi.fn(async () => Response.json({ data: { id: 'saved-search' } }));
    const update = {
      name: 'Filtered search',
      scope: { url: 'https://olx.uz/search?q=sewing&city=1', parameters: {} },
      schedules: [],
    };
    await createScfdClient({ fetch }).updatePipeline('saved-search', update);
    const [url, init] = fetch.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toContain('api/pipelines/saved-search');
    expect(init.method).toBe('PUT');
    expect(JSON.parse(String(init.body))).toEqual(update);
  });
  it('carries the key in a header and advances only the server cursor', async () => {
    const fetch = vi.fn(async () => Response.json({ data: { data: [], next: 'opaque-safe-cursor', hasMore: false } }));
    const api = createScfdClient({ apiKey: 'hv_fixture', baseUrl: 'https://scfd.example.test', fetch });
    const result = await api.pull('subscription', 'previous:cursor');
    expect(result.ok && result.value.next).toBe('opaque-safe-cursor');
    const [url, init] = fetch.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toContain('cursor=previous%3Acursor');
    expect(url).not.toContain('hv_fixture');
    expect(new Headers(init.headers).get('X-Api-Key')).toBe('hv_fixture');
  });

  it('rejects malformed cursor responses', async () => {
    const api = createScfdClient({ fetch: vi.fn(async () => Response.json({ data: { data: [], next: 42 } })) });
    const result = await api.pull('subscription');
    expect(result.ok).toBe(false);
  });

  it('reads a source’s runs a token page at a time with its filters, and has no older-runs read left', async () => {
    const page = {
      items: [{ id: 'run-2', pipelineId: 'fashion', status: 'failed' }],
      pageSize: 30,
      nextPageToken: 'token-2',
      totalCount: 31,
      counts: { all: 31, needsAttention: 1, pipelines: [{ pipelineId: 'fashion', all: 31, needsAttention: 1 }] },
    };
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: page }));
    const api = createScfdClient({ fetch });
    expect('listOlderRuns' in api).toBe(false);
    expect(Object.keys(api).filter((name) => /older/i.test(name))).toEqual([]);

    const result = await api.listPostSourceRuns!('source 1', {
      pipelineId: 'fashion',
      needsAttention: true,
      pageToken: 'token-1',
      pageSize: 30,
    });
    expect(result.ok && result.value).toEqual(page);
    const first = new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/sources/one');
    expect(first.pathname).toBe('/api/post-sources/source%201/runs');
    expect(Object.fromEntries(first.searchParams)).toEqual({
      pipelineId: 'fashion',
      needsAttention: 'true',
      pageToken: 'token-1',
      pageSize: '30',
    });
    const last = await api.listPostSourceRuns!('s', {});
    expect(last.ok).toBe(true);
    expect(new URL(String(fetch.mock.calls[1]![0]), 'https://console.example/').search).toBe('');

    for (const broken of [
      { ...page, counts: undefined },
      { ...page, nextPageToken: 7 },
      { ...page, totalCount: -1 },
      { ...page, items: [{ status: 'failed' }] },
    ]) {
      const client = createScfdClient({ fetch: vi.fn(async () => Response.json({ data: broken })) });
      expect((await client.listPostSourceRuns!('s', {})).ok).toBe(false);
    }
  });
});
