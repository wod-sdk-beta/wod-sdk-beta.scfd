import { describe, expect, it, vi } from 'vitest';
import { ContentSourceRunLimits, type ContentSourceRunPage } from '../src/contracts';
import { createScfdClient } from '../src/kit';

const page: ContentSourceRunPage = {
  items: [
    { id: 'r1', pipelineId: 'p1', status: 'failed', isAttentionNeeded: true } as ContentSourceRunPage['items'][number],
  ],
  pageSize: 30,
  nextPageToken: 'next',
  totalCount: 12,
  counts: { all: 40, needsAttention: 12, pipelines: [{ pipelineId: 'p1', all: 40, needsAttention: 12 }] },
};

describe('source runs client', () => {
  it('reads a source page on its route with the filters, token and size as the query string', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: page }));
    const api = createScfdClient({ fetch });

    const result = await api.listContentSourceRuns!('source/1', {
      pipelineId: 'p1',
      isAttentionNeeded: true,
      pageToken: 'a+b/c=',
      pageSize: 40,
    });

    expect(result.ok && result.value).toEqual(page);
    const url = new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/sources/one/runs');
    expect(url.pathname).toBe('/api/content-sources/source%2F1/runs');
    expect(Object.fromEntries(url.searchParams)).toEqual({
      pipelineId: 'p1',
      isAttentionNeeded: 'true',
      pageToken: 'a+b/c=',
      pageSize: '40',
    });
  });

  it('leaves out what the caller did not set, and sends a false attention filter', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () =>
      Response.json({ data: { ...page, nextPageToken: undefined } }),
    );
    const api = createScfdClient({ fetch });

    const first = await api.listContentSourceRuns!('s', {});
    await api.listContentSourceRuns!('s', { isAttentionNeeded: false });

    expect(first.ok && first.value.nextPageToken).toBeUndefined();
    expect(new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/').search).toBe('');
    expect(
      new URL(String(fetch.mock.calls[1]![0]), 'https://console.example/').searchParams.get('isAttentionNeeded'),
    ).toBe('false');
  });

  it('rejects a page without its counts, total or row ids', async () => {
    for (const broken of [
      { ...page, counts: undefined },
      { ...page, totalCount: -1 },
      { ...page, items: [{ pipelineId: 'p1' }] },
      { ...page, counts: { ...page.counts, pipelines: [{ pipelineId: 'p1', all: 'many' }] } },
      { ...page, nextPageToken: 7 },
    ]) {
      const api = createScfdClient({ fetch: vi.fn(async () => Response.json({ data: broken })) });
      expect((await api.listContentSourceRuns!('s', {})).ok).toBe(false);
    }
  });

  it('declares the server page sizes', () => {
    expect(ContentSourceRunLimits).toEqual({ default: 30, max: 100 });
  });
});

describe('run audit client', () => {
  it('asks for the newest attempts first by the query name the backend binds', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: [] }));
    const api = createScfdClient({ fetch });

    await api.pipelineStages!.audit('r1', 0, 20, undefined, true);
    await api.pipelineStages!.audit('r1', 20, 20);

    const asked = fetch.mock.calls.map((call) => new URL(String(call[0]), 'https://console.example/'));
    expect(Object.fromEntries(asked[0]!.searchParams)).toEqual({ offset: '0', limit: '20', isNewestFirst: 'true' });
    expect(Object.fromEntries(asked[1]!.searchParams)).toEqual({ offset: '20', limit: '20' });
  });
});
