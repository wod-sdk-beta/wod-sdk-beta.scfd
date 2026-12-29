import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { ArrowUpRight, Megaphone, ZoomIn } from 'lucide-vue-next';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { shallowRef } from 'vue';
import { type ScfdConsole, ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';
import { dateTimeOf } from '../src/admin/scfdConsole/DateWords';
import type { ContentSourceOverviewModel, ContentSourcePostModel, ContentSourcePostPage } from '../src/contracts';
import type { ScfdClient } from '../src/kit';
import ContentSourcePostsTab from '../src/admin/scfdConsole/ContentSourcePostsTab.vue';
import { hasIcon } from './Icons';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
const wrappers: VueWrapper[] = [];

const source: ContentSourceOverviewModel = {
  contentSourceId: 'source-1',
  isAvailable: true,
  name: 'Afisha',
  key: 'afisha_uz',
  platformInstanceType: 'other',
  contentSourceStatus: 'active',
  url: 'https://afisha.uz/',
  readMethod: 'page',
  status: 'healthy',
  sections: [],
  newPostsDaily: [],
  health: { hostKey: 'afisha.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

const post = (id: string, extra: Partial<ContentSourcePostModel> = {}): ContentSourcePostModel => ({
  postId: id,
  title: 'Concert ' + id,
  type: 'event',
  status: 'live',
  revision: 1,
  firstSeenAt: '2026-11-16T00:00:00Z',
  lastUpdatedAt: '2026-11-16T00:00:00Z',
  language: 'ru',
  url: 'https://afisha.uz/ru/' + id,
  imageUrls: [],
  ...extra,
});
const page = (items: ContentSourcePostModel[]): ContentSourcePostPage => ({
  items,
  matched: items.length,
  total: items.length,
  nextCursor: null,
  ignored: [],
  defaultPageSize: 2,
  maxPageSize: 6,
  facets: [],
});

beforeEach(() => {
  session = {
    client: shallowRef({}),
    queryContentSourcePosts: vi.fn().mockResolvedValue(ResultExtensions.ok(page([post('one')]))),
    reportReadFailure: vi.fn(),
    navigation: shallowRef({ href: () => '/post', go: vi.fn() }),
    sectionLabel: () => 'Concerts',
    sectionParts: () => ({ name: 'Concerts', locale: 'ru' }),
  } as unknown as ScfdConsole;
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) if (wrapper.exists()) wrapper.unmount();
  vi.restoreAllMocks();
});

async function mountTab(view: 'rows' | 'cards', items: ContentSourcePostModel[]) {
  vi.mocked(session.queryContentSourcePosts).mockResolvedValue(ResultExtensions.ok(page(items)));
  const wrapper = mount(ContentSourcePostsTab, { props: { source, view }, attachTo: document.body });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

/** The content of the tooltip whose trigger is the given element, not of the first tooltip on the page. */
function tooltipOf(wrapper: VueWrapper, element: Element) {
  return wrapper
    .findAllComponents(Tooltip)
    .find((tooltip) => tooltip.findAll('[data-post-date]').some((found) => found.element === element))
    ?.props('content');
}

describe('posts cards', () => {
  /** Whether each card says a photo lies behind its pills, which otherwise take the darker shade. */
  const pictured = (wrapper: VueWrapper) =>
    wrapper.findAll('[data-post-card]').map((card) => card.attributes('data-pictured') !== undefined);

  it('keeps the darker pills of a card with no photo until its photo has loaded', async () => {
    const wrapper = await mountTab('cards', [post('bare'), post('shown', { imageUrls: ['https://afisha.uz/a.jpg'] })]);
    expect(pictured(wrapper)).toEqual([false, false]);
    await wrapper.get('[data-post-image]').trigger('load');
    expect(pictured(wrapper)).toEqual([false, true]);
  });

  it('keeps the darker pills on a card whose photo fails, before and after the failure', async () => {
    const wrapper = await mountTab('cards', [post('broken', { imageUrls: ['https://afisha.uz/a.jpg'] })]);
    expect(pictured(wrapper)).toEqual([false]);
    await wrapper.get('[data-post-image]').trigger('error');
    expect(pictured(wrapper)).toEqual([false]);
    expect(wrapper.find('[aria-label="Image unavailable"]').exists()).toBe(true);
  });

  it('follows the photo the carousel shows, not the ones beside it', async () => {
    const imageUrls = ['https://afisha.uz/a.jpg', 'https://afisha.uz/b.jpg'];
    const wrapper = await mountTab('cards', [post('two', { imageUrls })]);
    await wrapper.findAll('[data-post-image]')[0]!.trigger('load');
    expect(pictured(wrapper)).toEqual([true]);
    await wrapper.get('button[aria-label="Next slide"]').trigger('click');
    expect(pictured(wrapper)).toEqual([false]);
    await wrapper.findAll('[data-post-image]')[1]!.trigger('load');
    expect(pictured(wrapper)).toEqual([true]);
  });

  const photos = (count: number) => Array.from({ length: count }, (_, at) => `https://afisha.uz/${at}.jpg`);
  const drawn = (wrapper: VueWrapper) => wrapper.findAll('[data-post-image]').map((image) => image.attributes('src'));

  it.each(['pointerenter', 'focusin'])(
    'draws the shown photo alone until %s, then the two beside it',
    async (event) => {
      const imageUrls = photos(4);
      const wrapper = await mountTab('cards', [post('four', { imageUrls })]);
      expect(drawn(wrapper)).toEqual([imageUrls[0]]);
      await wrapper.get('[data-post-card]').trigger(event);
      expect(drawn(wrapper)).toEqual([imageUrls[0], imageUrls[1], imageUrls[3]]);
      const loading = wrapper.findAll('[data-post-image]').map((image) => image.attributes('loading'));
      expect(loading).toEqual(['lazy', 'eager', 'eager']);
    },
  );

  it('draws the photos beside each turned slide, and keeps the drawn ones', async () => {
    const imageUrls = photos(6);
    const wrapper = await mountTab('cards', [post('six', { imageUrls })]);
    const next = wrapper.get('button[aria-label="Next slide"]');
    await next.trigger('click');
    expect(drawn(wrapper)).toEqual(imageUrls.slice(0, 3));
    await next.trigger('click');
    await next.trigger('click');
    expect(drawn(wrapper)).toEqual(imageUrls.slice(0, 5));
  });

  it('fetches a stored photo by the same rule, and once', async () => {
    const asset = (at: number) => `00000000-0000-4000-8000-00000000000${at}`;
    const fetched = vi.fn().mockResolvedValue(ResultExtensions.ok(new Blob(['photo'], { type: 'image/png' })));
    const client = shallowRef({ getContentSourceAsset: fetched } as unknown as ScfdClient);
    session = { ...session, client };
    const imageUrls = [1, 2, 3, 4].map((at) => `/api/content-sources/${asset(0)}/assets/${asset(at)}`);
    vi.mocked(session.queryContentSourcePosts).mockResolvedValue(
      ResultExtensions.ok(page([post('stored', { imageUrls })])),
    );
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source, view: 'cards' },
      global: { provide: { [ScfdConsoleKey as symbol]: session } },
    });
    wrappers.push(wrapper);
    await flushPromises();
    const assets = () => fetched.mock.calls.map((call) => call[1] as string).sort();
    expect(assets()).toEqual([asset(1)]);
    await wrapper.get('[data-post-card]').trigger('pointerenter');
    await flushPromises();
    expect(assets()).toEqual([asset(1), asset(2), asset(4)]);
    await wrapper.get('button[aria-label="Next slide"]').trigger('click');
    await flushPromises();
    await wrapper.get('button[aria-label="Previous slide"]').trigger('click');
    await flushPromises();
    expect(assets()).toEqual([asset(1), asset(2), asset(3), asset(4)]);
  });
});

describe('posts rows', () => {
  it('shows the posted and the collected age in the dates cell, each with its exact time on hover', async () => {
    const now = Date.now();
    const postedAt = new Date(now - 3 * 24 * 60 * 60_000).toISOString();
    const firstSeenAt = new Date(now - 5 * 60 * 60_000).toISOString();
    const wrapper = await mountTab('rows', [post('one', { postedAt, firstSeenAt })]);
    const cells = wrapper.get('[role="rowgroup"] > [role="row"]').findAll('[role="cell"]');
    const dates = cells[3]!;
    const posted = dates.get('[data-post-date="posted"]');
    expect(posted.text()).toBe('3 days ago');
    expect(posted.attributes()).toMatchObject({ tabindex: '0', 'aria-label': 'Posted 3 days ago' });
    expect(posted.get('time').attributes('datetime')).toBe(postedAt);
    expect(hasIcon(wrapper, posted.element, Megaphone)).toBe(true);
    expect(tooltipOf(wrapper, posted.element)).toBe(dateTimeOf(postedAt));
    const collected = dates.get('[data-post-date="collected"]');
    expect(collected.text()).toBe('5 hours ago');
    expect(collected.attributes('aria-label')).toBe('Collected 5 hours ago');
    expect(hasIcon(wrapper, collected.element, ZoomIn)).toBe(true);
    expect(tooltipOf(wrapper, collected.element)).toBe(dateTimeOf(firstSeenAt));
    expect(wrapper.findAll('[role="columnheader"]').map((header) => header.text())).toEqual([
      'Post',
      'Kind',
      'Collection section',
      'Dates',
    ]);
  });

  it.each(['rows', 'cards'] as const)('says when a post was removed from its source, on %s', async (view) => {
    const goneAt = new Date(Date.now() - 3 * 60 * 60_000).toISOString();
    const wrapper = await mountTab(view, [post('gone', { status: 'gone', goneAt }), post('live')]);
    expect(wrapper.findAll(`time[datetime="${goneAt}"]`)).toHaveLength(1);
    const said = view === 'rows' ? wrapper.text() : wrapper.get('[data-post-age="removed"]').attributes('aria-label');
    expect(said).toMatch(/removed\s*3 hours ago/i);
  });

  it('marks a post with no publication time and still gives its collection', async () => {
    const wrapper = await mountTab('rows', [post('one')]);
    const dates = wrapper.get('[role="rowgroup"] > [role="row"]').findAll('[role="cell"]')[3]!;
    expect(dates.find('[data-post-date="posted"]').exists()).toBe(false);
    expect(dates.text()).toContain('—');
    expect(dates.find('[data-post-date="collected"]').exists()).toBe(true);
  });
});

describe('posts cards', () => {
  it('opens the original through the shared button, or says why it cannot', async () => {
    const wrapper = await mountTab('cards', [
      post('one'),
      post('gone', { status: 'gone' }),
      post('nolink', { url: 'javascript:alert(1)' }),
    ]);
    const [live, gone, noLink] = wrapper.findAll('ul[aria-label="Posts"] > li');
    const open = live!.get('[data-open-original="link"]');
    expect(open.attributes()).toMatchObject({
      href: 'https://afisha.uz/ru/one',
      target: '_blank',
      rel: 'noopener noreferrer',
      'aria-label': 'Open the original of Concert one',
    });
    expect(hasIcon(wrapper, open.element, ArrowUpRight)).toBe(true);
    expect(gone!.find('a[target="_blank"]').exists()).toBe(false);
    expect(gone!.get('[data-open-original="unavailable"]').attributes('aria-label')).toBe('Removed from the source');
    expect(noLink!.get('[data-open-original="unavailable"]').attributes('aria-label')).toBe('No link to the original');
  });
});
