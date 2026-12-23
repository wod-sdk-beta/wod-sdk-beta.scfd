import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import { dateTimeOf } from '../src/admin/scfdConsole/ContentSourceWords';
import type { ContentSourceOverviewModel, ContentSourcePostModel, ContentSourcePostPage } from '../src/contracts';
import ContentSourcePostsTab from '../src/admin/scfdConsole/ContentSourcePostsTab.vue';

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
  it('darkens the tint under the white pills of a card with no picture, and only there', async () => {
    const wrapper = await mountTab('cards', [post('bare'), post('shown', { imageUrls: ['https://afisha.uz/a.jpg'] })]);
    const cards = wrapper.findAll('.group\\/post-card');
    expect(cards).toHaveLength(2);
    expect(cards[0]!.classes()).toContain('[--tint-shade:rgb(0_0_0/0.6)]');
    expect(cards[1]!.classes()).not.toContain('[--tint-shade:rgb(0_0_0/0.6)]');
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
    expect(posted.get('svg').classes()).toContain('lucide-megaphone-icon');
    expect(tooltipOf(wrapper, posted.element)).toBe(dateTimeOf(postedAt));
    const collected = dates.get('[data-post-date="collected"]');
    expect(collected.text()).toBe('5 hours ago');
    expect(collected.attributes('aria-label')).toBe('Collected 5 hours ago');
    expect(collected.get('svg').classes()).toContain('lucide-zoom-in-icon');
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

  it('drops the section and dates columns by the tab’s own width, not the viewport', async () => {
    const wrapper = await mountTab('rows', [post('one')]);
    const row = wrapper.get('[role="rowgroup"] > [role="row"]');
    expect(row.classes()).toContain('@max-[46rem]/filters:grid-cols-[minmax(0,1fr)_6rem]');
    expect(row.classes().some((name) => name.startsWith('max-md:'))).toBe(false);
    const [, , section, dates] = row.findAll('[role="cell"]');
    expect(section!.classes()).toContain('@max-[46rem]/filters:hidden');
    expect(dates!.classes()).toContain('@max-[46rem]/filters:hidden');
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
    expect(open.get('svg').classes()).toContain('lucide-arrow-up-right-icon');
    expect(gone!.find('a[target="_blank"]').exists()).toBe(false);
    expect(gone!.get('[data-open-original="unavailable"]').attributes('aria-label')).toBe('Removed from the source');
    expect(noLink!.get('[data-open-original="unavailable"]').attributes('aria-label')).toBe('No link to the original');
  });
});
