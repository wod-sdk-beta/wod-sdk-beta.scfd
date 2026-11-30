import { shallowRef } from 'vue';
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ResultExtensions } from '@wow-two-beta/fe/foundation/results';
import type { HarvestConsole, PostDetails } from '../src/admin/harvestConsole/HarvestConsole';
import type { ListingProjection, PostModel } from '../src/contracts';
import PostPanel from '../src/admin/harvestConsole/PostPanel.vue';

let session: HarvestConsole;
vi.mock('../src/admin/harvestConsole/HarvestConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/harvestConsole/HarvestConsole')>()),
  useHarvestConsole: () => session,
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
    containerId: 'olx',
    state: 'live',
    revision: 1,
    base: { schema: 'wow2.post.v1', kind: extras ? 'listing' : 'post', title: 'A post', extras },
    links: [],
    fieldSources: {},
    firstSeenAtUtc: '2026-11-27T09:00:00Z',
    lastChangedAtUtc: '2026-11-27T09:00:00Z',
  } as unknown as PostModel;
  return { post, revisions: [] };
}

async function mountPost(details: PostDetails) {
  session = {
    overviewOf: () => undefined,
    capabilities: shallowRef({}),
    canReadPostProcessing: shallowRef(false),
    readPost: async () => ResultExtensions.ok(details),
    querySourcePosts: async () => ResultExtensions.ok({ items: [] }),
  } as unknown as HarvestConsole;
  const wrapper = mount(PostPanel, {
    props: { sourceId: 'olx', postId: 'post-1' },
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
});
