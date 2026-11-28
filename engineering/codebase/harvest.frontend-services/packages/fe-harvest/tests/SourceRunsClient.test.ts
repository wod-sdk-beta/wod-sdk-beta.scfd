import { describe, expect, it, vi } from 'vitest';
import { SourceRunLimits, type SourceRunPage } from '../src/contracts';
import { createHarvestClient } from '../src/kit';

const page: SourceRunPage = {
  items: [{ id: 'r1', pipelineId: 'p1', status: 'failed', needsAttention: true } as SourceRunPage['items'][number]],
  pageSize: 30,
  nextPageToken: 'next',
  totalCount: 12,
  counts: { all: 40, needsAttention: 12, pipelines: [{ pipelineId: 'p1', all: 40, needsAttention: 12 }] },
};

describe('source runs client', () => {
  it('reads a source page on its route with the filters, token and size as the query string', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data: page }));
    const api = createHarvestClient({ fetch });

    const result = await api.listSourceRuns!('source/1', {
      pipelineId: 'p1',
      needsAttention: true,
      pageToken: 'a+b/c=',
      pageSize: 40,
    });

    expect(result.ok && result.value).toEqual(page);
    const url = new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/sources/one/activity');
    expect(url.pathname).toBe('/api/sources/source%2F1/runs');
    expect(Object.fromEntries(url.searchParams)).toEqual({
      pipelineId: 'p1',
      needsAttention: 'true',
      pageToken: 'a+b/c=',
      pageSize: '40',
    });
  });

  it('leaves out what the caller did not set, and sends a false attention filter', async () => {
    const fetch = vi.fn<typeof globalThis.fetch>(async () =>
      Response.json({ data: { ...page, nextPageToken: undefined } }),
    );
    const api = createHarvestClient({ fetch });

    const first = await api.listSourceRuns!('s', {});
    await api.listSourceRuns!('s', { needsAttention: false });

    expect(first.ok && first.value.nextPageToken).toBeUndefined();
    expect(new URL(String(fetch.mock.calls[0]![0]), 'https://console.example/').search).toBe('');
    expect(
      new URL(String(fetch.mock.calls[1]![0]), 'https://console.example/').searchParams.get('needsAttention'),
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
      const api = createHarvestClient({ fetch: vi.fn(async () => Response.json({ data: broken })) });
      expect((await api.listSourceRuns!('s', {})).ok).toBe(false);
    }
  });

  it('declares the server page sizes', () => {
    expect(SourceRunLimits).toEqual({ default: 30, max: 100 });
  });
});
