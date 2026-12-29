import { describe, expect, it, vi } from 'vitest';
import { createSubjectsClient, type SubjectsClient } from '../src/kit';

const Base = 'https://scfd.example.test';

/** A client whose service answers `data` to every read, and the addresses it asked for. */
function serve(data: unknown, baseUrl = `${Base}/`) {
  const fetch = vi.fn<typeof globalThis.fetch>(async () => Response.json({ data }));
  const client = createSubjectsClient({ baseUrl, apiKey: 'hv_fixture', fetch });
  const asked = () => fetch.mock.calls.map(([input]) => String(input).replace(Base, ''));
  return { client, fetch, asked };
}

const page = { data: [], next: '', hasMore: false };
const timeline = { id: 'week', name: 'Week', years: [] };

describe('subjects client', () => {
  it.each<[string, unknown, (client: SubjectsClient) => Promise<unknown>, string]>([
    ['search', page, (client) => client.search(), '/api/subjects'],
    [
      'search with every filter',
      page,
      (client) => client.search({ q: ' week ', year: 2024, type: 'event', domain: 'style-fashion', limit: 100 }),
      '/api/subjects?q=week&year=2024&type=event&domain=style-fashion&limit=100',
    ],
    [
      'the page after another',
      page,
      (client) => client.search({ year: 2024, limit: 100, cursor: 'n2' }),
      '/api/subjects?year=2024&limit=100&cursor=n2',
    ],
    ['one subject', timeline, (client) => client.get('a/b'), '/api/subjects/a%2Fb'],
    [
      'a subject’s posts',
      page,
      (client) => client.posts('week', { year: 2024, role: 'report', limit: 200, cursor: 'n2' }),
      '/api/subjects/week/posts?year=2024&role=report&limit=200&cursor=n2',
    ],
    [
      'the calendar',
      [],
      (client) => client.calendar({ from: '2026-01-01', to: '2026-02-01', domain: 'style-fashion', type: 'event' }),
      '/api/subjects/calendar?from=2026-01-01&to=2026-02-01&domain=style-fashion&type=event',
    ],
    [
      'the change feed',
      page,
      (client) => client.events({ cursor: 'c1', limit: 500, type: 'listing', domain: 'real-estate' }),
      '/api/subjects/events?cursor=c1&limit=500&type=listing&domain=real-estate',
    ],
  ])('reads %s by its route and query names', async (_read, data, read, address) => {
    const { client, fetch, asked } = serve(data);

    expect(await read(client)).toMatchObject({ ok: true });
    expect(asked()).toEqual([address]);
    expect(new Headers(fetch.mock.calls[0]![1]!.headers).get('X-Api-Key')).toBe('hv_fixture');
  });

  it('leaves a blank search out of the query', async () => {
    const { client, asked } = serve(page);
    await client.search({ q: '   ', domain: '' });
    expect(asked()).toEqual(['/api/subjects']);
  });

  it.each<[string, unknown, (client: SubjectsClient) => Promise<unknown>]>([
    ['a search row without an id', { ...page, data: [{ name: 'Week' }] }, (client) => client.search()],
    ['subjects that are a bare list', [], (client) => client.search()],
    ['a subject without its years', { id: 'week', name: 'Week' }, (client) => client.get('week')],
    ['posts that are a bare list', [], (client) => client.posts('week')],
    ['a calendar entry without a subject', [{ id: 'x' }], (client) => client.calendar({ from: 'a', to: 'b' })],
    ['a feed row without an event id', { data: [{}], next: '', hasMore: false }, (client) => client.events()],
  ])('fails %s as an answer it cannot read', async (_case, data, read) => {
    const { client } = serve(data);
    expect(await read(client)).toMatchObject({ ok: false, failure: { code: 'protocol' } });
  });
});
