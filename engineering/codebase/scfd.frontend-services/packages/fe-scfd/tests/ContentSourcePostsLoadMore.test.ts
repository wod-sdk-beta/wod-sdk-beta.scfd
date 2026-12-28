import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import type { LoadMore } from '@wod-sdk-beta/fe/foundation/virtualization';
import { LoadMoreButton } from '@wod-sdk-beta/fe/presentation/actions';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { defineComponent, h, shallowRef, type ShallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import type {
  ContentSourceOverviewModel,
  ContentSourcePostModel,
  ContentSourcePostPage,
  ContentSourcePostQuery,
  RunStatus,
} from '../src/contracts';
import ContentSourcePostsTab from '../src/admin/scfdConsole/ContentSourcePostsTab.vue';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
const wrappers: VueWrapper[] = [];

/** Layout the tests give the list, since happy-dom lays nothing out: a 600 px scroller, a 40 px header, 64 px rows. */
const ViewportHeight = 600;
const HeaderHeight = 40;
const RowHeight = 64;

const source = (runId = 'run-1', status: RunStatus = 'completed'): ContentSourceOverviewModel => ({
  contentSourceId: 'source-1',
  isAvailable: true,
  name: 'Afisha',
  key: 'afisha_uz',
  platformInstanceType: 'other',
  url: 'https://afisha.uz/',
  readMethod: 'page',
  status: 'healthy',
  contentSourceStatus: 'active',
  postCount: 120,
  sections: [],
  newPostsDaily: [],
  lastPostFollowUpCapture: {
    runId,
    pipelineId: 'pipeline-1',
    triggerType: 'schedule',
    status,
    at: '2026-11-17T00:00:00Z',
    newPosts: 1,
    found: 1,
  },
  health: { hostKey: 'afisha.uz', minDelayMs: 5000, consecutiveFailures: 0 },
});

const post = (id: string): ContentSourcePostModel => ({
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
});

const page = (items: ContentSourcePostModel[], total: number, nextCursor: string | null): ContentSourcePostPage => ({
  items,
  matched: total,
  total,
  nextCursor,
  ignored: [],
  defaultPageSize: 30,
  maxPageSize: 90,
  facets: [{ key: 'type', options: [{ value: 'event', label: 'Event', count: total }] }],
});

/** A source of `count` posts served by offset cursors; a filter or search names its own posts. */
function serve(count = 120, fresh: () => readonly ContentSourcePostModel[] = () => []) {
  return async (_id: string, selection: ContentSourcePostQuery) => {
    const prefix = selection.filters?.type?.length ? 'kind-' : selection.search ? 'search-' : 'post-';
    const all = [...fresh(), ...Array.from({ length: count }, (_, index) => post(`${prefix}${index}`))];
    const start = selection.cursor ? Number(selection.cursor) : 0;
    const items = all.slice(start, start + (selection.limit ?? 30));
    const end = start + items.length;
    return ResultExtensions.ok(page(items, all.length, end < all.length ? String(end) : null));
  };
}

const query = () => vi.mocked(session.queryContentSourcePosts);
const reads = () => query().mock.calls.map(([, selection]) => selection);

beforeEach(() => {
  session = {
    client: shallowRef({}),
    queryContentSourcePosts: vi.fn(serve()),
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

function mountTab(current: ShallowRef<ContentSourceOverviewModel> = shallowRef(source())) {
  const Host = defineComponent({
    setup: () => () =>
      h('div', { style: 'overflow-y: auto' }, [h(ContentSourcePostsTab, { source: current.value, view: 'rows' })]),
  });
  const wrapper = mount(Host, { attachTo: document.body });
  wrappers.push(wrapper);
  const scroller = wrapper.element as HTMLElement;
  Object.defineProperty(scroller, 'clientHeight', { configurable: true, get: () => ViewportHeight });
  const listTop = () => HeaderHeight - scroller.scrollTop;
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
    const box = (top: number, height: number) =>
      ({ top, bottom: top + height, height, left: 0, right: 0, width: 0, x: 0, y: top }) as DOMRect;
    if (this === scroller) return box(0, ViewportHeight);
    if (this.getAttribute('role') === 'rowgroup') {
      const padding = ['padding-block-start', 'padding-block-end']
        .map((name) => Number.parseFloat(this.style.getPropertyValue(name)) || 0)
        .reduce((sum, value) => sum + value, 0);
      return box(listTop(), padding + this.children.length * RowHeight);
    }
    const index = this.getAttribute('data-load-more-index');
    if (index !== null) return box(listTop() + Number(index) * RowHeight, RowHeight);
    return box(0, 0);
  });
  const tab = wrapper.findComponent(ContentSourcePostsTab);
  const loader = () => (tab.vm as unknown as { loader: LoadMore<ContentSourcePostModel, string, unknown> }).loader;
  return { wrapper, tab, scroller, loader, current };
}

/** Scrolls until the list's end is 100 px below the viewport — inside the lookahead at rest. */
function scrollNearEnd(scroller: HTMLElement) {
  const list = scroller.querySelector<HTMLElement>('[role="rowgroup"]')!;
  const height = list.getBoundingClientRect().height;
  scroller.scrollTop = Math.max(0, HeaderHeight + height - ViewportHeight + 100);
  scroller.dispatchEvent(new Event('scroll'));
}

const frames = () => new Promise((resolve) => setTimeout(resolve, 80));
const showMoreButton = (wrapper: VueWrapper) => wrapper.get('[data-load-more] button');
/** Shown to the eye while the list waits for a press; once it loads on, the SDK keeps it for a screen reader alone. */
const isButtonShown = (wrapper: VueWrapper) =>
  wrapper.find('[data-load-more] button').exists() &&
  wrapper.findComponent(LoadMoreButton).props('loader').state.value === 'gated';
const rowCount = (wrapper: VueWrapper) => wrapper.findAll('[role="rowgroup"] > [role="row"]').length;

describe('Posts load more', () => {
  it('shows the first 30 posts with Show more, and reads nothing by scroll until it is pressed', async () => {
    const { wrapper, scroller, loader } = mountTab();
    await flushPromises();
    expect(rowCount(wrapper)).toBe(30);
    expect(reads()).toEqual([expect.objectContaining({ limit: 30, search: '', filters: {}, sortType: 'posted' })]);
    expect(reads()[0]?.cursor).toBeUndefined();
    expect(loader().state.value).toBe('gated');
    expect(isButtonShown(wrapper)).toBe(true);
    expect(showMoreButton(wrapper).text()).toBe('Show more');
    scrollNearEnd(scroller);
    await frames();
    expect(query()).toHaveBeenCalledTimes(1);
  });

  it('loads 30 more on Show more, focuses the first new post, then continues by scroll', async () => {
    const { wrapper, scroller, loader } = mountTab();
    await flushPromises();
    scrollNearEnd(scroller);
    await frames();
    await showMoreButton(wrapper).trigger('click');
    await flushPromises();
    expect(reads()[1]).toMatchObject({ cursor: '30', limit: 30 });
    expect(loader().items.value).toHaveLength(60);
    expect(loader().state.value).toBe('automatic');
    expect(isButtonShown(wrapper)).toBe(false);
    const focused = document.activeElement as HTMLElement;
    expect(focused.hasAttribute('data-post-link')).toBe(true);
    expect(focused.closest('[data-load-more-index]')?.getAttribute('data-load-more-index')).toBe('30');
    scrollNearEnd(scroller);
    await vi.waitFor(() => expect(reads()[2]).toMatchObject({ cursor: '60' }));
    await flushPromises();
    expect(loader().items.value.length).toBeGreaterThan(60);
  });

  it('reports a failed next page once across two presses and brings the plain Show more back', async () => {
    const failure = ApiFailureFactory.create('transport');
    const { wrapper, loader } = mountTab();
    await flushPromises();
    query().mockResolvedValueOnce(ResultExtensions.fail(failure));
    await showMoreButton(wrapper).trigger('click');
    await flushPromises();
    expect(loader().state.value).toBe('gated');
    expect(isButtonShown(wrapper)).toBe(true);
    expect(showMoreButton(wrapper).text()).toBe('Show more');
    query().mockResolvedValueOnce(ResultExtensions.fail(failure));
    await showMoreButton(wrapper).trigger('click');
    await flushPromises();
    expect(session.reportReadFailure).toHaveBeenCalledTimes(1);
    expect(session.reportReadFailure).toHaveBeenCalledWith('Could not load more posts.', failure);
    expect(wrapper.text()).not.toMatch(/Retry|Could not/);
    await showMoreButton(wrapper).trigger('click');
    await flushPromises();
    expect(loader().state.value).toBe('automatic');
    expect(loader().items.value).toHaveLength(60);
  });

  it('resets on a filter change: the read in flight is aborted, stand-ins show, then the new first page', async () => {
    const { wrapper, tab, loader } = mountTab();
    await flushPromises();
    query().mockImplementationOnce(() => new Promise(() => undefined));
    void loader().showMore();
    const continuation = query().mock.calls.at(-1)?.[2];
    let finish!: () => void;
    query().mockImplementationOnce(
      (id, selection) =>
        new Promise((resolve) => {
          finish = () => void serve()(id, selection).then(resolve);
        }),
    );
    tab.getComponent({ name: 'ContentSourceFilterBar' }).vm.$emit('update:filters', { type: ['event'] });
    await flushPromises();
    expect(continuation?.aborted).toBe(true);
    expect(loader().state.value).toBe('firstLoad');
    expect(rowCount(wrapper)).toBe(0);
    expect(wrapper.findAll('[role="rowgroup"] > [aria-hidden="true"]').length).toBeGreaterThan(0);
    expect(reads().at(-1)).toMatchObject({ filters: { type: ['event'] } });
    expect(reads().at(-1)?.cursor).toBeUndefined();
    finish();
    await flushPromises();
    expect(
      loader()
        .items.value.map((item) => item.postId)
        .slice(0, 2),
    ).toEqual(['kind-0', 'kind-1']);
    expect(loader().items.value).toHaveLength(30);
    expect(rowCount(wrapper)).toBeGreaterThan(0);
  });

  it('restores the loaded posts and the scroll on return from a post, and refreshes the head', async () => {
    const first = mountTab();
    await flushPromises();
    await showMoreButton(first.wrapper).trigger('click');
    await flushPromises();
    first.scroller.scrollTop = 500;
    first.scroller.dispatchEvent(new Event('scroll'));
    await vi.waitFor(() => expect(first.loader().snapshot().scrollOffset).toBe(500 - HeaderHeight));
    first.wrapper.unmount();
    vi.restoreAllMocks();
    const count = query().mock.calls.length;
    const second = mountTab();
    await flushPromises();
    expect(second.loader().items.value).toHaveLength(60);
    expect(second.loader().state.value).toBe('automatic');
    expect(second.scroller.scrollTop).toBe(500);
    expect(query()).toHaveBeenCalledTimes(count + 1);
    expect(reads().at(-1)?.cursor).toBeUndefined();
  });

  it('refreshes the head when the source’s collection changes, and holds new posts behind the pill while away', async () => {
    let fresh: readonly ContentSourcePostModel[] = [];
    query().mockImplementation(serve(120, () => fresh));
    const { wrapper, scroller, loader, current } = mountTab();
    await flushPromises();
    await showMoreButton(wrapper).trigger('click');
    await flushPromises();
    scroller.scrollTop = 900;
    scroller.dispatchEvent(new Event('scroll'));
    await frames();
    const count = query().mock.calls.length;
    fresh = [post('new-1'), post('new-2')];
    current.value = source('run-2', 'running');
    await flushPromises();
    expect(query()).toHaveBeenCalledTimes(count + 1);
    expect(reads().at(-1)?.cursor).toBeUndefined();
    expect(loader().pendingCount.value).toBe(2);
    expect(loader().items.value[0]?.postId).toBe('post-0');
    const pill = wrapper.findAll('button').find((button) => button.text() === '2 new posts');
    expect(pill).toBeDefined();
    await pill!.trigger('click');
    await flushPromises();
    expect(
      loader()
        .items.value.slice(0, 3)
        .map((item) => item.postId),
    ).toEqual(['new-1', 'new-2', 'post-0']);
  });

  it('reads the head on tab focus and sets no polling timer', async () => {
    const interval = vi.spyOn(globalThis, 'setInterval');
    const { wrapper } = mountTab();
    await flushPromises();
    await showMoreButton(wrapper).trigger('click');
    await flushPromises();
    const count = query().mock.calls.length;
    document.dispatchEvent(new Event('visibilitychange'));
    await flushPromises();
    expect(query()).toHaveBeenCalledTimes(count + 1);
    expect(reads().at(-1)?.cursor).toBeUndefined();
    expect(interval).not.toHaveBeenCalled();
  });
});

describe('Posts load more after Show more was pressed (§17 Q1)', () => {
  it('stays automatic across a filter change and a search change — no second press', async () => {
    const { wrapper, tab, scroller, loader } = mountTab();
    await flushPromises();
    await showMoreButton(wrapper).trigger('click');
    await flushPromises();
    expect(loader().state.value).toBe('automatic');

    tab.getComponent({ name: 'ContentSourceFilterBar' }).vm.$emit('update:filters', { type: ['event'] });
    await flushPromises();
    expect(loader().items.value[0]?.postId).toBe('kind-0');
    expect(loader().state.value).toBe('automatic');
    expect(isButtonShown(wrapper)).toBe(false);
    const filtered = query().mock.calls.length;
    scrollNearEnd(scroller);
    await vi.waitFor(() => expect(query().mock.calls.length).toBeGreaterThan(filtered));
    expect(reads()[filtered]).toMatchObject({ cursor: '30', filters: { type: ['event'] } });

    await flushPromises();
    // Back at the top, so only the reader's next scroll can ask for the search's second page.
    scroller.scrollTop = 0;
    scroller.dispatchEvent(new Event('scroll'));
    await frames();
    await wrapper.get('input[aria-label="Search posts"]').setValue('Concert');
    await vi.waitFor(() => expect(reads().at(-1)).toMatchObject({ search: 'Concert' }));
    await flushPromises();
    expect(loader().state.value).toBe('automatic');
    expect(isButtonShown(wrapper)).toBe(false);
    const searched = query().mock.calls.length;
    scrollNearEnd(scroller);
    await vi.waitFor(() => expect(query().mock.calls.length).toBeGreaterThan(searched));
    expect(reads()[searched]).toMatchObject({ cursor: '30', search: 'Concert' });
  });

  it('shows Show more again after a filter change when it was never pressed', async () => {
    const { wrapper, tab, loader } = mountTab();
    await flushPromises();
    tab.getComponent({ name: 'ContentSourceFilterBar' }).vm.$emit('update:filters', { type: ['event'] });
    await flushPromises();
    expect(loader().state.value).toBe('gated');
    expect(isButtonShown(wrapper)).toBe(true);
  });
});
