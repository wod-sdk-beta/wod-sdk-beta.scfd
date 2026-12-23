import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, nextTick, ref, shallowRef, type ShallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type { ContentSourceOverviewModel, ContentSourcePostModel, ContentSourcePostPage } from '../src/contracts';
import ContentSourcePostsTab from '../src/admin/scfdConsole/ContentSourcePostsTab.vue';
import { InertPillVariant } from '@wod-sdk-beta/fe/presentation/display';
import { useContentSourcePostPages } from '../src/admin/scfdConsole/UseContentSourcePostPages';
import { useContentSourcesView } from '../src/admin/scfdConsole/UseContentSourcesView';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
const wrappers: VueWrapper[] = [];

const source = (id = 'source-1', runId = 'run-1'): ContentSourceOverviewModel => ({
  contentSourceId: id,
  isAvailable: true,
  name: 'Afisha',
  key: 'afisha_uz',
  platformInstanceType: 'other',
  url: 'https://afisha.uz/',
  readMethod: 'page',
  status: 'healthy',
  sections: [],
  newPostsDaily: [],
  lastPostFollowUpCapture: {
    runId,
    pipelineId: 'pipeline-1',
    status: 'completed',
    at: '2026-11-17T00:00:00Z',
    newPosts: 1,
    found: 1,
  },
  health: { hostKey: 'afisha.uz', minDelayMs: 5000, consecutiveFailures: 0 },
});

const post = (id: string, extra: Partial<ContentSourcePostModel> = {}): ContentSourcePostModel => ({
  postId: id,
  title: 'Concert ' + id,
  type: 'event',
  status: 'live',
  revision: 1,
  firstSeenAt: '2026-11-16T00:00:00Z',
  lastUpdatedAt: '2026-11-16T00:00:00Z',
  language: 'ru',
  startsAt: '2026-11-18',
  url: 'https://afisha.uz/ru/' + id,
  ...extra,
});
const page = (items: ContentSourcePostModel[], extra: Partial<ContentSourcePostPage> = {}): ContentSourcePostPage => ({
  items,
  matched: items.length,
  total: items.length,
  nextCursor: null,
  defaultPageSize: 2,
  maxPageSize: 6,
  facets: [
    { key: 'type', options: [{ value: 'event', label: 'Event', count: items.length }] },
    { key: 'section', options: [{ value: 'concerts', label: 'Concerts', count: items.length }] },
    { key: 'language', options: [{ value: 'ru', label: 'Russian', count: items.length }] },
    {
      key: 'availability',
      options: [
        { value: 'live', label: 'Live', count: items.length },
        { value: 'gone', label: 'Gone', count: 0 },
      ],
    },
  ],
  ...extra,
});
const ok = (value: ContentSourcePostPage) => ResultExtensions.ok(value);
const query = () => vi.mocked(session.queryContentSourcePosts);

beforeEach(() => {
  session = {
    client: shallowRef({}),
    queryContentSourcePosts: vi.fn().mockResolvedValue(ok(page([post('one')]))),
    reportReadFailure: vi.fn(),
    navigation: shallowRef({ href: () => '/post', go: vi.fn() }),
    sectionLabel: () => 'Concerts',
    sectionParts: () => ({ name: 'Concerts', locale: 'ru' }),
  } as unknown as ScfdConsole;
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) if (wrapper.exists()) wrapper.unmount();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

function mountPages(current = shallowRef(source())) {
  let result!: ReturnType<typeof useContentSourcePostPages>;
  const component = defineComponent({
    setup() {
      const list = ref<HTMLElement | null>(null);
      result = useContentSourcePostPages(() => current.value, list);
      return () =>
        h('section', { style: 'overflow-y: auto; height: 200px' }, [
          h(
            'div',
            { ref: list },
            result.loader.rows.value.map((row) =>
              h('p', { key: row.key, ...result.loader.itemAttrs(row.index) }, row.item?.title),
            ),
          ),
        ]);
    },
  });
  const wrapper = mount(component, { attachTo: document.body });
  wrappers.push(wrapper);
  return { wrapper, result, current };
}
const idsOf = (result: ReturnType<typeof useContentSourcePostPages>) =>
  result.loader.items.value.map((item) => item.postId);

describe('remembered post browsing', () => {
  it('isolates source-gallery browsing when a different connection opens the same pool', () => {
    const saved = useContentSourcesView(session);
    saved.value.search = 'private query';
    saved.value.scrollTop = 250;
    saved.value.collapsed.add('group-1');
    (session.client as ShallowRef).value = {};
    expect(saved.value.search).toBe('');
    expect(saved.value.scrollTop).toBe(0);
    expect(saved.value.collapsed.size).toBe(0);
  });

  it('restores filters, search, loaded posts and scroll after leaving the post list, then refreshes the head', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    // The list's top follows its scroller, so the loader can read how far the reader scrolled.
    vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
      const scroller = this.parentElement?.tagName === 'SECTION' ? this.parentElement : undefined;
      const top = scroller ? -scroller.scrollTop : 0;
      return { top, bottom: top + 1000, height: 1000, left: 0, right: 0, width: 0, x: 0, y: top } as DOMRect;
    });
    query().mockImplementation(async (_id, selection) =>
      ok(
        page([post(selection.cursor ? 'two' : 'one')], {
          matched: 2,
          total: 2,
          nextCursor: selection.cursor ? null : 'next',
        }),
      ),
    );
    const first = mountPages();
    await flushPromises();
    first.result.search.value = 'Concert';
    await vi.advanceTimersByTimeAsync(250);
    await flushPromises();
    first.result.setFilter('availability', ['live']);
    await flushPromises();
    await first.result.loader.showMore();
    first.wrapper.element.scrollTop = 285;
    first.wrapper.element.dispatchEvent(new Event('scroll'));
    await vi.waitFor(() => expect(first.result.loader.snapshot().scrollOffset).toBe(285));
    first.wrapper.unmount();
    const count = query().mock.calls.length;
    const second = mountPages();
    await flushPromises();
    expect(second.result.search.value).toBe('Concert');
    expect(second.result.filters.value).toEqual({ availability: ['live'] });
    expect(idsOf(second.result)).toEqual(['one', 'two']);
    expect(second.result.loader.state.value).toBe('end');
    expect(second.wrapper.element.scrollTop).toBe(285);
    // The return is the refresh on open: one head read, no continuation and no first-page reload.
    expect(query()).toHaveBeenCalledTimes(count + 1);
    expect(query().mock.calls.at(-1)?.[1]).toMatchObject({ search: 'Concert', filters: { availability: ['live'] } });
    expect(query().mock.calls.at(-1)?.[1].cursor).toBeUndefined();
  });

  it('isolates remembered results by source and connection', async () => {
    const first = mountPages();
    await flushPromises();
    first.result.setFilter('type', ['event']);
    await flushPromises();
    first.wrapper.unmount();

    const otherContentSource = mountPages(shallowRef(source('source-2')));
    await flushPromises();
    expect(otherContentSource.result.filters.value).toEqual({});
    otherContentSource.wrapper.unmount();

    (session.client as ShallowRef).value = {};
    const otherConnection = mountPages();
    await flushPromises();
    expect(otherConnection.result.filters.value).toEqual({});
  });

  it('waits out the search debounce, settles a failed search unavailable with one notice, and a refresh recovers', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    const { result } = mountPages();
    await flushPromises();
    const failure = ApiFailureFactory.create('transport');
    query().mockResolvedValueOnce(ResultExtensions.fail(failure));
    result.search.value = 'Missing';
    expect(idsOf(result)).toEqual(['one']);
    await vi.advanceTimersByTimeAsync(250);
    await flushPromises();
    expect(result.loader.state.value).toBe('unavailable');
    expect(result.loader.region.value.error).not.toBeNull();
    expect(session.reportReadFailure).toHaveBeenCalledTimes(1);
    expect(session.reportReadFailure).toHaveBeenCalledWith("Could not load this source's posts.", failure);
    query().mockResolvedValueOnce(ok(page([post('updated')])));
    await result.loader.refresh();
    expect(result.loader.state.value).toBe('end');
    expect(idsOf(result)).toEqual(['updated']);
    expect(query().mock.calls.at(-1)?.[1].search).toBe('Missing');
  });

  it('refreshes the head on a new collection and keeps the continued pages, holding the arrival behind the pill', async () => {
    query().mockResolvedValueOnce(ok(page([post('one')], { matched: 2, total: 2, nextCursor: 'next' })));
    query().mockResolvedValueOnce(ok(page([post('two')], { matched: 2, total: 2 })));
    const { result, current } = mountPages();
    await flushPromises();
    await result.loader.showMore();
    query().mockResolvedValueOnce(ok(page([post('new'), post('one')], { matched: 3, total: 3 })));
    current.value = source('source-1', 'run-2');
    await flushPromises();
    expect(query().mock.calls.at(-1)?.[1].cursor).toBeUndefined();
    expect(idsOf(result)).toEqual(['one', 'two']);
    expect(result.loader.pendingCount.value).toBe(1);
    expect(result.loader.total.value).toBe(3);
    await result.loader.showPending();
    expect(idsOf(result)).toEqual(['new', 'one', 'two']);
  });

  it('refreshes the head when a section’s last run moves to a finished Post Content Processing run, not on an unchanged refresh', async () => {
    const run = (runId: string, status: 'running' | 'completed') => ({
      runId,
      pipelineId: 'pipeline-1',
      type: 'postContentProcessing',
      status,
      at: '2026-11-17T00:00:00Z',
      newPosts: 0,
      found: 0,
    });
    const withRun = (runId: string, status: 'running' | 'completed') =>
      ({
        ...source(),
        sections: [{ pipelineId: 'pipeline-1', lastRun: run(runId, status) }],
      }) as unknown as ContentSourceOverviewModel;
    const { current } = mountPages(shallowRef(withRun('processing-1', 'completed')));
    await flushPromises();
    const calls = query().mock.calls.length;
    current.value = withRun('processing-1', 'completed');
    await flushPromises();
    expect(query()).toHaveBeenCalledTimes(calls);
    current.value = withRun('processing-2', 'completed');
    await flushPromises();
    expect(query()).toHaveBeenCalledTimes(calls + 1);
    expect(query().mock.calls.at(-1)?.[1].cursor).toBeUndefined();
  });

  it('keeps the offset and the load in flight when a refresh replaces the same source', async () => {
    query().mockResolvedValueOnce(ok(page([post('one')], { matched: 2, total: 2, nextCursor: 'next' })));
    const { wrapper, result, current } = mountPages();
    await flushPromises();
    query().mockImplementationOnce(() => new Promise(() => undefined));
    void result.loader.showMore();
    const signal = query().mock.calls.at(-1)?.[2];
    wrapper.element.scrollTop = 120;
    // The console's periodic refresh hands the tab a new overview object for the same source.
    current.value = { ...current.value };
    wrapper.element.scrollTop = 150;
    await flushPromises();
    expect(signal?.aborted).toBe(false);
    expect(result.loader.isLoadingNext.value).toBe(true);
    expect(query()).toHaveBeenCalledTimes(2);
    expect(wrapper.element.scrollTop).toBe(150);
  });

  it('ignores an older filter request after another selection has completed', async () => {
    const { result } = mountPages();
    await flushPromises();
    let finish!: (value: ReturnType<typeof ok>) => void;
    query().mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          finish = resolve;
        }),
    );
    result.setFilter('type', ['event']);
    const signal = query().mock.calls.at(-1)?.[2];
    query().mockResolvedValueOnce(ok(page([post('current')])));
    result.setFilter('availability', ['live']);
    await flushPromises();
    expect(signal?.aborted).toBe(true);
    finish(ok(page([post('obsolete')])));
    await flushPromises();
    expect(idsOf(result)).toEqual(['current']);
    expect(result.displayedFilters.value).toEqual({ type: ['event'], availability: ['live'] });
  });
});

describe('post list review refinements', () => {
  /** The summary's count as a wide container reads it; the compact `1 / 4` sits beside it, hidden by a query. */
  const countOf = (wrapper: ReturnType<typeof mount>) =>
    wrapper.get('[data-filter-summary-count] > span > span').text();

  it('ends the filter bar with the summary: the match count, the advanced filters button and removable chips', async () => {
    query().mockResolvedValue(ok(page([post('one')], { total: 4 })));
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: { ...source(), postCount: 4 }, view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const bar = wrapper.get('[data-source-filter-bar]');
    const row = bar.get('[role="group"][aria-label="Filter posts"]');
    expect(row.element.lastElementChild?.lastElementChild).toBe(wrapper.get('[data-filter-summary]').element);
    expect(bar.classes()).toContain('@container');
    await wrapper.get('[data-filter-summary-filters]').trigger('click');
    await flushPromises();
    await wrapper.get('[data-filter-option="live"]').trigger('click');
    await flushPromises();
    expect(query().mock.calls.at(-1)?.[1].filters).toEqual({ availability: ['live'] });
    expect(countOf(wrapper)).toBe('1 of 4');
    expect(wrapper.get('[data-filter-summary-filters]').attributes('aria-label')).toBe('Filters (1)');
    expect(wrapper.text()).not.toContain('1 post ·');
    const remove = wrapper.get('button[aria-label="Remove Availability: Live filter"]');
    await remove.trigger('click');
    await flushPromises();
    expect(query().mock.calls.at(-1)?.[1].filters).toEqual({});
    expect(wrapper.find('button[aria-label="Remove Availability: Live filter"]').exists()).toBe(false);
    expect(wrapper.find('ul[aria-label="Posts"] [aria-label="Russian"]').exists()).toBe(false);
  });

  it('opens the advanced filters from the summary and badges the panel values in effect, the type and search apart', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: { ...source(), postCount: 4 }, view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    await wrapper.get('[data-filter-summary-filters]').trigger('click');
    await flushPromises();
    for (const name of ['Section', 'Availability'])
      expect(wrapper.find(`[role="group"][aria-label="${name}"]`).exists()).toBe(true);
    await wrapper.get('[data-filter-option="event"]').trigger('click');
    await wrapper.get('[data-filter-option="concerts"]').trigger('click');
    await wrapper.get('[data-filter-option="live"]').trigger('click');
    await wrapper.get('input[aria-label="Search posts"]').setValue('concert');
    await vi.advanceTimersByTimeAsync(300);
    await flushPromises();
    expect(query().mock.calls.at(-1)?.[1]).toMatchObject({
      search: 'concert',
      filters: { type: ['event'], section: ['concerts'], availability: ['live'] },
    });
    expect(wrapper.get('[data-filter-summary-badge]').text()).toBe('2');
  });

  it('counts the posts with nothing narrowing them, holds a placeholder while a filter reloads, and clears it all', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: { ...source(), postCount: 4 }, view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const clear = () => wrapper.get('[data-filter-summary-clear]');
    expect(countOf(wrapper)).toBe('1 of 1');
    expect(clear().attributes('disabled')).toBeDefined();
    let finish!: (value: ReturnType<typeof ok>) => void;
    query().mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          finish = resolve;
        }),
    );
    await wrapper.get('[data-filter-option="event"]').trigger('click');
    await nextTick();
    expect(wrapper.get('[data-filter-summary-count]').attributes('aria-busy')).toBe('true');
    finish(ok(page([post('one')], { total: 4 })));
    await flushPromises();
    expect(countOf(wrapper)).toBe('1 of 4');
    await wrapper.get('input[aria-label="Search posts"]').setValue('concert');
    await vi.advanceTimersByTimeAsync(300);
    await flushPromises();
    await wrapper.get('[data-filter-option="collected"]').trigger('click');
    await clear().trigger('click');
    await vi.advanceTimersByTimeAsync(300);
    await flushPromises();
    expect(query().mock.calls.at(-1)?.[1]).toMatchObject({ search: '', filters: {}, sortType: 'collected' });
    expect((wrapper.get('input[aria-label="Search posts"]').element as HTMLInputElement).value).toBe('');
    expect(clear().attributes('disabled')).toBeDefined();
  });

  it('counts the matches against the query total, and against the sections until the first page lands', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    let finish!: (value: ReturnType<typeof ok>) => void;
    query().mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          finish = resolve;
        }),
    );
    const unsent = { ...source(), sections: [{ posts: 3 }, { posts: 2 }] } as unknown as ContentSourceOverviewModel;
    const wrapper = mount(ContentSourcePostsTab, { props: { source: unsent, view: 'cards' }, attachTo: document.body });
    wrappers.push(wrapper);
    await flushPromises();
    expect(wrapper.getComponent({ name: 'FilterSummary' }).props('total')).toBe(5);
    finish(ok(page([post('one'), post('two')], { total: 7 })));
    await flushPromises();
    query().mockResolvedValue(ok(page([post('one')], { total: 7 })));
    await wrapper.get('input[aria-label="Search posts"]').setValue('concert');
    await vi.advanceTimersByTimeAsync(300);
    await flushPromises();
    expect(countOf(wrapper)).toBe('1 of 7');
  });

  it('keeps the language dropdown in the panel, and drops the cards’ language pill while every match shares one', async () => {
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    expect(wrapper.find('[role="group"][aria-label="Filter posts"] [aria-label="Russian"]').exists()).toBe(false);
    expect(wrapper.find('ul[aria-label="Posts"] [data-post-language]').exists()).toBe(false);

    query().mockResolvedValue(
      ok(
        page([post('one'), post('two', { language: 'uz' })], {
          facets: [
            {
              key: 'language',
              options: [
                { value: 'ru', label: 'Russian', count: 1 },
                { value: 'uz', label: 'Uzbek', count: 1 },
              ],
            },
          ],
        }),
      ),
    );
    const several = mount(ContentSourcePostsTab, {
      props: { source: source('source-2'), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(several);
    await flushPromises();
    expect(several.findAll('ul[aria-label="Posts"] [data-post-language]')).toHaveLength(2);
    await several.get('[data-filter-summary-filters]').trigger('click');
    await flushPromises();
    const language = several.getComponent({ name: 'PillSelect' });
    expect(language.props('label')).toBe('Language');
    expect(language.props('options')).toHaveLength(2);
  });

  it('shows posted and collected ages on cards and event timing in rows', async () => {
    const now = Date.now();
    const postedAt = new Date(now - 16 * 60 * 60_000).toISOString();
    const firstSeenAt = new Date(now - 8 * 60 * 60_000).toISOString();
    query().mockResolvedValue(
      ok(
        page([
          post('gone', {
            status: 'gone',
            eventTimingType: 'finished',
            pipelineId: 'pipeline-1',
            postedAt,
            firstSeenAt,
          }),
        ]),
      ),
    );
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'rows' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    expect(wrapper.get('[role="rowgroup"]').text()).toContain('removed');
    expect(wrapper.get('[role="rowgroup"]').text()).toContain('finished');
    await wrapper.setProps({ view: 'cards' });
    await nextTick();
    const card = wrapper.get('ul[aria-label="Posts"] > li');
    expect(card.text()).not.toContain('finished');
    expect(card.text()).not.toContain('concerts');
    const [posted, collected] = card.findAll('[data-post-age]');
    expect(posted!.text()).toBe('16 h');
    expect(posted!.attributes('aria-label')).toBe('Posted 16 hours ago');
    expect(posted!.get('time').attributes('datetime')).toBe(postedAt);
    expect(posted!.get('svg').classes()).toContain('lucide-file-plus-icon');
    expect(collected!.text()).toBe('8 h');
    expect(collected!.attributes('aria-label')).toBe('Collected 8 hours ago');
    expect(collected!.get('time').attributes('datetime')).toBe(firstSeenAt);
    expect(collected!.get('svg').classes()).toContain('lucide-folder-down-icon');
    expect(wrapper.get('[role="img"][aria-label="Removed from the source"]').attributes('tabindex')).toBe('0');
    expect(wrapper.find('[title]').exists()).toBe(false);
  });

  it('shows the updated pill only when the post changed more than a minute after it was first seen', async () => {
    const now = Date.now();
    const firstSeenAt = new Date(now - 8 * 60 * 60_000).toISOString();
    const lastUpdatedAt = new Date(now - 2 * 60 * 60_000).toISOString();
    query().mockResolvedValue(
      ok(
        page([
          post('changed', { firstSeenAt, lastUpdatedAt }),
          post('same', { firstSeenAt, lastUpdatedAt: firstSeenAt }),
        ]),
      ),
    );
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const [changed, same] = wrapper.findAll('ul[aria-label="Posts"] > li');
    const updated = changed!.get('[data-post-age="updated"]');
    expect(updated.text()).toBe('2 h');
    expect(updated.attributes('aria-label')).toBe('Updated 2 hours ago');
    expect(updated.get('time').attributes('datetime')).toBe(lastUpdatedAt);
    expect(updated.get('svg').classes()).toContain('lucide-folder-sync-icon');
    expect(same!.find('[data-post-age="collected"]').exists()).toBe(true);
    expect(same!.find('[data-post-age="updated"]').exists()).toBe(false);
  });

  it('anchors the card blur to the content block at the foot: a child of it, feathered 2rem above its top edge', async () => {
    query().mockResolvedValue(
      ok(
        page([
          post('one', { imageUrl: 'https://afisha.uz/media/one.jpg' }),
          post('two', { title: 'Concert two ' + 'long '.repeat(20) }),
        ]),
      ),
    );
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const cards = wrapper.findAll('ul[aria-label="Posts"] > li');
    expect(cards).toHaveLength(2);
    for (const card of cards) {
      const content = card.get('a[data-post-link]').element.closest('[data-media-card-panel]')!;
      const blurs = card.findAll('[class*="surface-blur-xl"]').filter((layer) => layer.classes().includes('-top-8'));
      expect(blurs).toHaveLength(1);
      const blur = blurs[0]!;
      expect(blur.element.parentElement).toBe(content);
      expect(content.classList.contains('relative')).toBe(true);
      expect(blur.classes()).toEqual(
        expect.arrayContaining(['inset-x-0', 'bottom-0', '-top-8', 'from-shade-80', 'via-shade-45']),
      );
      for (const property of ['mask-image', '-webkit-mask-image']) {
        expect(blur.classes()).toContain(`[${property}:linear-gradient(to_top,black_calc(100%_-_2rem),transparent)]`);
      }
      expect(card.html()).not.toContain('h-3/5');
    }
  });

  it('labels listings real estate, without their place or offer, and shows dated facts while keeping the title as the link name', async () => {
    const firstSeenAt = '2026-11-20T10:00:00Z';
    const postedAt = '2026-11-19';
    const availableFrom = '2026-12-01';
    const rent = post('flat', {
      type: 'listing',
      title: 'A two-room apartment',
      firstSeenAt,
      postedAt,
      listing: {
        propertyType: 'apartment',
        transactionType: 'rent',
        rooms: 2,
        availableFrom,
        district: 'Chilonzor tumani',
        city: 'Toshkent shahri',
      },
    });
    const sale = post('sale', {
      type: 'listing',
      listing: { propertyType: 'apartment', transactionType: 'sale', availableFrom },
    });
    const unstated = post('unstated', { type: 'listing', listing: { rooms: 1 } });
    query().mockResolvedValue(ok(page([rent, sale, unstated])));
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const cards = wrapper.findAll('ul[aria-label="Posts"] > li');
    const [rental, forSale] = cards;
    const link = rental!.get('a[data-post-link]');
    expect(link.text()).toBe('');
    expect(link.attributes('aria-label')).toBe(rent.title);
    for (const card of cards) {
      const category = card.get('[data-media-card-top="start"] [data-listing-category]');
      expect(category.text()).toBe('real estate');
      expect(category.get('svg').classes()).toContain('lucide-house-icon');
      expect(card.find('[data-listing-offer]').exists()).toBe(false);
      expect(card.find('[data-listing-place]').exists()).toBe(false);
    }
    expect(rental!.text()).not.toMatch(/Chilonzor|Toshkent|for rent/);
    expect(rental!.findAll('[data-post-age] time').map((time) => time.attributes('datetime'))).toEqual([
      postedAt,
      firstSeenAt,
      availableFrom,
    ]);
    expect(forSale!.find('[data-post-age="available"]').exists()).toBe(false);
  });

  it('labels a listing row real estate in the row’s tone, without its place or offer', async () => {
    const flat = post('flat', {
      type: 'listing',
      listing: {
        transactionType: 'rent',
        district: 'Chilonzor tumani',
        city: 'Toshkent shahri',
        price: { amount: 400, currency: 'USD' },
      },
    });
    query().mockResolvedValue(ok(page([flat])));
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'rows' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const row = wrapper.get('[role="rowgroup"] > [role="row"]');
    const category = row.get('[data-listing-preview] [data-listing-category]');
    expect(category.text()).toBe('real estate');
    expect(category.attributes('data-variant')).toBe(InertPillVariant.Outline);
    expect(row.find('[data-listing-offer]').exists()).toBe(false);
    expect(row.find('[data-listing-place]').exists()).toBe(false);
    expect(row.text()).not.toMatch(/Chilonzor|Toshkent|for rent/);
  });

  it('tints a card’s pills by where they sit: tint on the photo, frost on the blurred panel', async () => {
    const flat = post('flat', {
      type: 'listing',
      postedAt: '2026-11-19',
      listing: {
        propertyType: 'apartment',
        transactionType: 'rent',
        rooms: 2,
        price: { amount: 400, currency: 'USD' },
      },
      duplicate: {
        groupId: 'g',
        referencePostId: 'one',
        referenceUrl: 'https://afisha.uz/one',
        matchType: 'exact',
        similarity: 1,
      },
    });
    query().mockResolvedValue(ok(page([flat, post('event')])));
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const cards = wrapper.findAll('ul[aria-label="Posts"] > li');
    const category = cards[0]!.get('[data-media-card-top="start"] [data-listing-category]');
    expect(category.attributes('data-variant')).toBe(InertPillVariant.Tint);
    expect(category.classes()).not.toContain('bg-black/45');
    for (const card of cards) {
      const panel = card.get('a[data-post-link]').element.closest('[data-media-card-panel]')!;
      const pills = [...panel.querySelectorAll('[data-variant]')];
      expect(pills.length).toBeGreaterThan(0);
      for (const pill of pills) {
        expect(pill.getAttribute('data-variant')).toBe(InertPillVariant.Frost);
        expect([...pill.classList].some((name) => name.startsWith('backdrop-blur'))).toBe(false);
      }
    }
    expect(cards[0]!.get('[data-media-card-panel]').text()).toContain('duplicate');
  });

  it('puts a post card’s label pills at its top start over the photo, each icon beside its lowercase label', async () => {
    query().mockResolvedValue(ok(page([post('show', { publisherCategory: 'Fashion' })])));
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const card = wrapper.get('ul[aria-label="Posts"] > li');
    const row = card.get('[data-media-card-top="start"] [data-card-top-pills]');
    const category = row.findAll('[data-variant]').find((pill) => pill.text() === 'fashion')!;
    expect(category.attributes('data-variant')).toBe(InertPillVariant.Tint);
    expect(category.find('[data-pill-leading] svg').exists()).toBe(true);
    expect(category.find('[data-pill-label] svg').exists()).toBe(false);
    expect(card.get('[data-media-card-panel]').find('[data-card-top-pills]').exists()).toBe(false);
  });

  it('keeps the title first when a mixed-language card has a keyboard tooltip', async () => {
    const result = page([post('ru'), post('uz', { language: 'uz' })]);
    query().mockResolvedValue(
      ok({
        ...result,
        facets: result.facets.map((facet) =>
          facet.key === 'language'
            ? {
                ...facet,
                options: [
                  { value: 'ru', label: 'Russian', count: 1 },
                  { value: 'uz', label: 'Uzbek', count: 1 },
                ],
              }
            : facet,
        ),
      }),
    );
    const wrapper = mount(ContentSourcePostsTab, {
      props: { source: source(), view: 'cards' },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    const card = wrapper.get('ul[aria-label="Posts"] > li');
    const stops = card.findAll('a[href],button:not([disabled]),[tabindex="0"]');
    expect(stops[0]!.text()).toBe('Concert ru');
    const language = card.get('[tabindex="0"][aria-label="Russian"]');
    expect(language.text()).toBe('ru');
    await language.trigger('focus');
    await vi.waitFor(() => expect(document.body.querySelector('[role="tooltip"]')?.textContent).toBe('Russian'));
    expect(card.find('[title]').exists()).toBe(false);
  });
});
