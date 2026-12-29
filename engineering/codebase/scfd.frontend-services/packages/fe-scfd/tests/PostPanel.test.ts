import { shallowRef } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { ScfdConsole, PostDetails } from '../src/admin/scfdConsole/ScfdConsole';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import type {
  ContentSourcePostModel,
  ListingProjection,
  PostModel,
  ContentSourceProcessedPostDetailsModel,
} from '../src/contracts';
import PostPanel from '../src/admin/scfdConsole/PostPanel.vue';

/** The session members the post page reads; a new one it reads must be added here. */
type PostSession = Pick<
  ScfdConsole,
  | 'overviewOf'
  | 'capabilities'
  | 'capabilityErrors'
  | 'openCapabilities'
  | 'retryCapabilities'
  | 'readPost'
  | 'queryContentSourcePosts'
  | 'readContentSourceProcessedPost'
  | 'pageTitle'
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
  schema: 'wod.listing.v1',
  property: { type: 'apartment' },
  unit: { rooms: 2, floor: 4, buildingFloors: 9, totalAreaM2: 58 },
  offers: [{ transactionType: 'rent', periodType: 'month', price: { amount: 400, currency: 'USD' } }],
  place: { city: 'Toshkent shahri', district: 'Chilonzor tumani' },
};

function postOf(extras?: Record<string, unknown>): PostDetails {
  const post = {
    id: 'post-1',
    status: 'live',
    revision: 1,
    base: { schema: 'wod.post.v1', type: extras ? 'listing' : 'post', title: 'A post', extras },
    links: [],
    fieldSources: {},
    firstSeenAtUtc: '2026-11-27T09:00:00Z',
    lastUpdatedAtUtc: '2026-11-27T09:00:00Z',
  } as unknown as PostModel;
  return { post, revisions: [] };
}

async function mountPost(
  details: PostDetails,
  { processed = false, listed }: { processed?: boolean; listed?: Partial<ContentSourcePostModel> } = {},
) {
  session = {
    overviewOf: () => undefined,
    capabilities: shallowRef({}),
    capabilityErrors: shallowRef({}),
    openCapabilities: () => () => undefined,
    retryCapabilities: async () => undefined,
    pageTitle: shallowRef<string>(),
    readPost: async () => ResultExtensions.ok(details),
    queryContentSourcePosts: async () => {
      const items = listed ? [listed as ContentSourcePostModel] : [];
      return ResultExtensions.ok({ items, matched: items.length, total: items.length, ignored: [], facets: [] });
    },
    readContentSourceProcessedPost: async () =>
      processed
        ? ResultExtensions.ok({} as ContentSourceProcessedPostDetailsModel)
        : ResultExtensions.fail(ApiFailureFactory.create('http', new Response(null, { status: 404 }))),
  } satisfies PostSession;
  const wrapper = mount(PostPanel, {
    props: { contentSourceId: 'olx', postId: 'post-1' },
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

  it('opens a venue’s place in both maps, and names its capture issues as a group', async () => {
    const page = await mountPost(postOf(), {
      listed: { venue: 'Humo Arena', city: 'Tashkent', captureFlags: ['source_warning:photos_incomplete'] },
    });
    const links = page.get('section[aria-label="Place"]').findAll('a[data-map-provider]');
    expect(links.map((link) => link.attributes('data-map-provider'))).toEqual(['yandex', 'google']);
    for (const link of links) expect(link.attributes('href')).toContain(encodeURIComponent('Humo Arena · Tashkent'));
    expect(page.get('[role="group"][aria-label="Capture issues"]').text()).toContain('Gallery incomplete');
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
          unit: { ...listing.unit, furnishingType: 'furnished' },
          property: { type: 'apartment', constructionType: 'brick' },
          features: [
            { code: 'internet', scopeType: 'unit', isPresent: true },
            { code: 'park', scopeType: 'nearby', isPresent: true },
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

/** The shown value of one fact in the Property panel, or nothing when the panel leaves the fact off. */
function factOf(page: Awaited<ReturnType<typeof mountPost>>, label: string) {
  const facts = page.get('section[aria-label="Property"]').findAll('dl > div');
  return facts
    .find((fact) => fact.get('dt').text() === label)
    ?.get('dd')
    .text();
}

/** A stored listing with `value` under every key the page formats; `listOf` shapes each of its lists. */
function storedListingOf(value: unknown, listOf: (...entries: unknown[]) => unknown) {
  return {
    schema: 'wod.listing.v1',
    property: {
      type: value,
      marketSegmentType: value,
      constructionType: value,
      buildYear: value,
      finishingType: value,
      renovationType: value,
    },
    unit: {
      rooms: value,
      floor: 4,
      buildingFloors: value,
      totalAreaM2: value,
      layoutType: value,
      roomConnectivityType: value,
      bathroomArrangementType: value,
      bathroomsMin: value,
      ceilingHeightM: value,
      furnishingType: value,
    },
    offers: [
      {
        transactionType: value,
        periodType: value,
        price: { amount: 400, currency: value, raw: value },
        previousPrice: { amount: 500, currency: value },
      },
    ],
    place: { city: value, district: value, address: value },
    features: listOf(value, { scopeType: 'unit', isPresent: true, code: value }),
    qualityFlags: listOf(value),
    unknownValues: listOf(value, { sourcePath: value, raw: value }),
  };
}

/** Values JSON can hold where the contract says text; the last object breaks any string conversion. */
const storedValues: [string, unknown][] = [
  ['a number', 7],
  ['a boolean', true],
  ['an object', { code: 'apartment' }],
  ['an object with its own toString', { toString: 'x', valueOf: 'y' }],
  ['an array', [{ toString: 'x' }]],
  ['a null', null],
];

describe('post page stored listing values that are not text', () => {
  it.each([
    ['a number', 7, '7'],
    ['a boolean', true, undefined],
    ['an object', { code: 'apartment' }, undefined],
  ])('renders the page with %s under property.type', async (_, kind, shown) => {
    const page = await mountPost(postOf({ listing: { ...listing, property: { type: kind } } }));
    expect(factOf(page, 'Property')).toBe(shown);
    expect(factOf(page, 'Floor')).toBe('Floor 4 of 9');
    expect(page.get('section[aria-label="Offer"]').text()).toContain('400 USD / month');
  });

  it.each(storedValues)('renders a listing with %s under every formatted key and list entry', async (_, value) => {
    const page = await mountPost(postOf({ listing: storedListingOf(value, (...entries) => entries) }));
    expect(factOf(page, 'Floor')).toContain('Floor 4');
    expect(page.get('section[aria-label="Offer"]').text()).toContain('400');
    expect(page.text()).not.toContain('[object Object]');
  });

  it.each([...storedValues.filter(([, value]) => !Array.isArray(value)), ['a word', 'flat'] as const])(
    'renders a listing with %s where its feature, flag and review lists belong',
    async (_, value) => {
      const page = await mountPost(postOf({ listing: storedListingOf(value, () => value) }));
      expect(factOf(page, 'Floor')).toContain('Floor 4');
      expect(page.find('[data-listing-features]').exists()).toBe(false);
      expect(page.find('details').exists()).toBe(false);
    },
  );

  it('leaves off what has no text and keeps the stated amounts', async () => {
    const value = { code: 'x' };
    const page = await mountPost(postOf({ listing: storedListingOf(value, (...entries) => entries) }));
    expect(page.findAll('section[aria-label="Property"] dt').map((term) => term.text())).toEqual(['Floor']);
    expect(page.find('section[aria-label="Building and finish"]').exists()).toBe(false);
    expect(page.find('section[aria-label="Place"]').exists()).toBe(false);
    expect(page.find('[data-listing-features]').exists()).toBe(false);
    const offer = page.get('section[aria-label="Offer"]');
    expect(offer.get('p').text()).toBe('400');
    expect(offer.get('dd').text()).toBe('500 · currency unstated');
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
