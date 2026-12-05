import { computed, shallowRef } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wow-two-beta/fe/foundation/results';
import type { ScfdConsole, PostDetails } from '../src/admin/scfdConsole/ScfdConsole';
import { ApiFailureFactory } from '@wow-two-beta/fe/foundation/http';
import type { ListingProjection, PostModel, PostSourceProcessedPostDetailsModel } from '../src/contracts';
import PostPanel from '../src/admin/scfdConsole/PostPanel.vue';

/** The session members the post page reads; a new one it reads must be added here. */
type PostSession = Pick<
  ScfdConsole,
  | 'overviewOf'
  | 'capabilities'
  | 'canReadProcessed'
  | 'readPost'
  | 'queryPostSourcePosts'
  | 'readPostSourceProcessedPost'
>;

let session: PostSession;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const listing: ListingProjection = {
  schema: 'wow2.listing.v1',
  property: { kind: 'apartment' },
  unit: { rooms: 2, floor: 4, buildingFloors: 9, totalAreaM2: 58 },
  offers: [{ transaction: 'rent', period: 'month', price: { amount: 400, currency: 'USD' } }],
  place: { city: 'Toshkent shahri', district: 'Chilonzor tumani' },
};

function postOf(extras?: Record<string, unknown>): PostDetails {
  const post = {
    id: 'post-1',
    state: 'live',
    revision: 1,
    base: { schema: 'wow2.post.v1', kind: extras ? 'listing' : 'post', title: 'A post', extras },
    links: [],
    fieldSources: {},
    firstSeenAtUtc: '2026-11-27T09:00:00Z',
    lastUpdatedAtUtc: '2026-11-27T09:00:00Z',
  } as unknown as PostModel;
  return { post, revisions: [] };
}

async function mountPost(details: PostDetails, { processed = false } = {}) {
  session = {
    overviewOf: () => undefined,
    capabilities: shallowRef({}),
    canReadProcessed: computed(() => true),
    readPost: async () => ResultExtensions.ok(details),
    queryPostSourcePosts: async () => ResultExtensions.ok({ items: [], matched: 0, total: 0, facets: [] }),
    readPostSourceProcessedPost: async () =>
      processed
        ? ResultExtensions.ok({} as PostSourceProcessedPostDetailsModel)
        : ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 404 }))),
  } satisfies PostSession;
  const wrapper = mount(PostPanel, {
    props: { postSourceId: 'olx', postId: 'post-1' },
    global: { stubs: { ConsoleLink: { template: '<a><slot /></a>' } } },
  });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

describe('post page listing facts', () => {
  it('shows the parsed rooms, m², floor, price and place on a listing post, with no map links', async () => {
    const page = await mountPost(postOf({ listing }));
    const property = page.get('section[aria-label="Property"]').text();
    expect(property).toContain('Rooms');
    expect(property).toContain('2');
    expect(property).toContain('58 m²');
    expect(property).toContain('Floor 4 of 9');
    expect(page.get('section[aria-label="Offer"]').text()).toContain('400 USD / month');
    expect(page.get('section[aria-label="Place"]').text()).toContain('Chilonzor tumani · Toshkent shahri');
    expect(page.find('[data-map-provider]').exists()).toBe(false);
  });

  it('shows no listing facts on a post that is not a listing', async () => {
    const page = await mountPost(postOf());
    expect(page.find('section[aria-label="Property"]').exists()).toBe(false);
    expect(page.find('section[aria-label="Offer"]').exists()).toBe(false);
    expect(page.text()).not.toMatch(/m²|Floor/);
  });

  it('splits the facts into the unit and its building, and gives each feature group its own panel', async () => {
    const page = await mountPost(
      postOf({
        listing: {
          ...listing,
          unit: { ...listing.unit, furnishing: 'furnished' },
          property: { kind: 'apartment', construction: 'brick' },
          features: [
            { code: 'internet', scope: 'unit', present: true },
            { code: 'park', scope: 'nearby', present: true },
          ],
        },
      }),
    );
    expect(page.get('section[aria-label="Property"]').text()).not.toContain('Brick');
    expect(page.get('section[aria-label="Building and finish"]').text()).toContain('Brick');
    expect(page.get('section[aria-label="Building and finish"]').text()).toContain('Furnished');
    expect(page.findAll('[data-listing-features]').map((panel) => panel.get('h2').text())).toEqual([
      'In the unit',
      'Nearby',
    ]);
  });
});

describe('post page processing', () => {
  it('links the processed post instead of listing processing results, and only when it exists', async () => {
    const unprocessed = await mountPost(postOf({ listing }));
    expect(unprocessed.find('[data-processed-link]').exists()).toBe(false);
    expect(unprocessed.text()).not.toContain('Processing results');
    const processed = await mountPost(postOf({ listing }), { processed: true });
    expect(processed.get('[data-processed-link]').text()).toContain('Open the processed post');
  });
});
