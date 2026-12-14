import { describe, expect, it, vi } from 'vitest';
import { createRegistryClient } from '../src/kit';

const serviceUrl = 'https://scfd.example.test';

function clientAnswering(response: () => Response, apiKey?: string) {
  const fetch = vi.fn<typeof globalThis.fetch>(async () => response());
  return { fetch, client: createRegistryClient({ baseUrl: `${serviceUrl}/`, fetch, ...(apiKey ? { apiKey } : {}) }) };
}

function requestOf(fetch: ReturnType<typeof vi.fn<typeof globalThis.fetch>>) {
  const [input, init] = fetch.mock.calls[0] ?? [];
  return input instanceof Request ? input : new Request(String(input), init);
}

describe('registry client', () => {
  it('reads the pool from the envelope and sends the key', async () => {
    const { fetch, client } = clientAnswering(() => Response.json({ data: [{ id: 's-1' }] }), 'hv_key');

    const result = await client.listContentSources();

    expect(result.ok && result.value).toEqual([{ id: 's-1' }]);
    const request = requestOf(fetch);
    expect(request.url).toBe(`${serviceUrl}/api/content-sources`);
    expect(request.headers.get('X-Api-Key')).toBe('hv_key');
  });

  it('reads pipelines from the pool without a filter', async () => {
    const { fetch, client } = clientAnswering(() => Response.json({ data: [] }));

    await client.listPipelines();

    expect(requestOf(fetch).url).toBe(`${serviceUrl}/api/pipelines`);
  });

  it('rejects a list whose items carry no id', async () => {
    const { client } = clientAnswering(() => Response.json({ data: [{ kind: 'pool' }] }));

    const result = await client.listContentSources();

    expect(result.ok).toBe(false);
  });

  it('passes pipelines with their scope and schedules and fails one without them', async () => {
    const pipeline = { id: 'pl', scope: { parameters: {} }, schedules: [] };
    expect((await clientAnswering(() => Response.json({ data: [pipeline] })).client.listPipelines()).ok).toBe(true);
    for (const bad of [
      { ...pipeline, scope: undefined },
      { ...pipeline, scope: [] },
      { ...pipeline, schedules: undefined },
      { ...pipeline, schedules: 'none' },
      { ...pipeline, id: undefined },
    ]) {
      const result = await clientAnswering(() => Response.json({ data: [bad] })).client.listPipelines();
      expect(!result.ok && result.failure.code).toBe('protocol');
    }
  });

  it('keeps sources to their id check', async () => {
    const { client } = clientAnswering(() => Response.json({ data: [{ id: 's-1' }] }));
    expect((await client.listContentSources()).ok).toBe(true);
  });
});
