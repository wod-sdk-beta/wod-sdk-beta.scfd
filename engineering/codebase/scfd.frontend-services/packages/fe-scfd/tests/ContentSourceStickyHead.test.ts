import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { afterEach, beforeAll, describe, expect, it, vi } from 'vitest';
import { computed, ref, shallowRef } from 'vue';
import { appFramePageKey, type AppFramePageContext } from '@wod-sdk-beta/fe/presentation/layout';
import type { ScfdConsole, ContentSourceTab } from '../src/admin/scfdConsole/ScfdConsole';
import type { ContentSourceOverviewModel } from '../src/contracts';
import ContentSourceRunsTab from '../src/admin/scfdConsole/ContentSourceRunsTab.vue';
import ContentSourcePanel from '../src/admin/scfdConsole/ContentSourcePanel.vue';
import ContentSourcePostsTab from '../src/admin/scfdConsole/ContentSourcePostsTab.vue';
import ContentSourceProcessedTab from '../src/admin/scfdConsole/ContentSourceProcessedTab.vue';
import { loadViews } from './LoadedViews';

beforeAll(loadViews);

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.unstubAllGlobals();
});

const source = {
  contentSourceId: 'source-1',
  isAvailable: true,
  name: 'Afisha.uz',
  key: 'www_afisha_uz',
  platformInstanceType: 'other',
  url: 'https://www.afisha.uz/',
  readMethod: 'page',
  postCount: 88,
  processedCount: 12,
  sections: [],
  newPostsDaily: [],
} as unknown as ContentSourceOverviewModel;

function useSession(extra: Record<string, unknown> = {}) {
  session = {
    overviewState: ref('ready'),
    navigation: shallowRef({ href: () => '/', go: vi.fn() }),
    canOperate: ref(true),
    can: () => true,
    client: shallowRef({ pipelineStages: true, listContentSourceRuns: () => new Promise(() => {}) }),
    overviewOf: () => source,
    contentSourceOf: () => undefined,
    refresh: vi.fn(),
    queryContentSourceProcessed: vi
      .fn()
      .mockResolvedValue(ResultExtensions.ok({ items: [], matched: 0, total: 0, facets: [] })),
    ...extra,
  } as unknown as ScfdConsole;
}

/** A stand-in for the frame's page context: locked while `locked` is set, as on a tablet or a desktop. */
function frameOf(locked: boolean): AppFramePageContext {
  return {
    isLocked: computed(() => locked),
    endClass: computed(() => 'pb-3 sm:pb-6 xl:pb-8'),
    register: () => () => undefined,
  };
}

/** The source page on a tab; every tab but `real` is a stub. With a frame, the page registers with it. */
async function mountPanel(tab: ContentSourceTab, real?: 'processed', frame?: AppFramePageContext) {
  useSession();
  const tabs = {
    ContentSourceOverviewTab: true,
    ContentSourcePostsTab: true,
    ContentSourceProcessedTab: real !== 'processed',
    ContentSourcePipelinesTab: true,
    ContentSourceRunsTab: true,
    ContentSourceSettingsTab: true,
  };
  const wrapper = mount(ContentSourcePanel, {
    props: { contentSourceId: 'source-1', tab },
    attachTo: document.body,
    global: {
      stubs: { ContentSourceHeader: true, ...tabs },
      ...(frame ? { provide: { [appFramePageKey as symbol]: frame } } : {}),
    },
  });
  wrappers.push(wrapper);
  await flushPromises();
  return wrapper;
}

/** Calls each observer back once, with the element it observes, as a browser does on `observe`. */
class InstantResizeObserver {
  constructor(private readonly callback: ResizeObserverCallback) {}
  observe(target: Element) {
    queueMicrotask(() =>
      this.callback([{ target, contentRect: { width: 0 } } as ResizeObserverEntry], this as unknown as ResizeObserver),
    );
  }
  unobserve() {}
  disconnect() {}
}

/** Draws the tab row and the open tab's filter bar at the given heights; every other element has no height. */
function stubHeights(tabRow: number, filterBar = 0) {
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
    const isFilterBar = this.hasAttribute('data-source-filter-bar');
    const height = this.hasAttribute('data-source-tab-row') ? tabRow : isFilterBar ? filterBar : 0;
    return { height, width: 0, top: 0, left: 0, right: 0, bottom: height, x: 0, y: 0 } as DOMRect;
  });
}

/* Where the head, the tab row and the filter bars stick is measured by `SourceSticky.browser.ts`. */
describe('source page locked head', () => {
  afterEach(() => vi.restoreAllMocks());

  it('puts the banner and the tabs in the layout head and the open tab in its body', async () => {
    const wrapper = await mountPanel('posts');
    const head = wrapper.get('[data-locked-head]');
    expect(head.find('content-source-header-stub').exists()).toBe(true);
    expect(head.find('[role="tablist"]').exists()).toBe(true);
    expect(head.find('[role="tabpanel"]').exists()).toBe(false);
    expect(wrapper.get('[data-locked-body]').find('[role="tabpanel"]').exists()).toBe(true);
  });

  it('marks the layout body as the scroll region while the frame locks the page', async () => {
    const wrapper = await mountPanel('posts', undefined, frameOf(true));
    const body = wrapper.get('[data-locked-body]');
    expect(body.attributes()).toHaveProperty('data-scroll-region');
    // The page measures nothing: no inline height or end space of its own.
    expect(wrapper.get('[data-source-page]').attributes('style') ?? '').not.toMatch(/--source-page/);
  });

  it('on a phone marks no scroll region, the tabs in a row of their own without the banner', async () => {
    const wrapper = await mountPanel('posts', undefined, frameOf(false));
    const row = wrapper.get('[data-source-tab-row]');
    expect(row.find('[role="tablist"]').exists()).toBe(true);
    expect(row.find('content-source-header-stub').exists()).toBe(false);
    // Unlocked, nothing in the page scrolls, so the page scrolls in the frame as before.
    const body = wrapper.get('[data-locked-body]');
    expect(body.attributes()).not.toHaveProperty('data-scroll-region');
  });

  it('measures the tab row into the offset a phone’s filter bars stick under', async () => {
    vi.stubGlobal('ResizeObserver', InstantResizeObserver);
    stubHeights(64);
    const wrapper = await mountPanel('posts');
    const page = wrapper.get('[data-source-page]').element as HTMLElement;
    expect(page.style.getPropertyValue('--source-tabs-height')).toBe('64px');
  });

  it('measures the filter bar of a tab once its code is here', async () => {
    vi.stubGlobal('ResizeObserver', InstantResizeObserver);
    stubHeights(64, 48);
    const wrapper = await mountPanel('processed', 'processed');
    const page = wrapper.get('[data-source-page]').element as HTMLElement;
    expect(page.style.getPropertyValue('--source-filter-height')).toBe('48px');
  });
});

describe('source tab filter bars', () => {
  it('holds the Posts filters in one bar at the top of the tab', async () => {
    useSession({
      queryContentSourcePosts: vi.fn().mockResolvedValue(
        ResultExtensions.ok({
          items: [],
          matched: 0,
          total: 0,
          nextCursor: null,
          defaultPageSize: 30,
          maxPageSize: 90,
          facets: [],
        }),
      ),
      sectionLabel: () => 'Concerts',
      sectionParts: () => ({ name: 'Concerts', locale: 'ru' }),
    });
    const wrapper = mount(ContentSourcePostsTab, { props: { source, view: 'rows' }, attachTo: document.body });
    wrappers.push(wrapper);
    await flushPromises();
    const bar = wrapper.get('[data-source-filter-bar]').element;
    expect(bar.querySelector('[role="group"][aria-label="Filter posts"]')).not.toBeNull();
    expect(bar.parentElement!.firstElementChild).toBe(bar);
    expect(bar.querySelector('input')).not.toBeNull();
  });

  it('holds the Processed filters in one bar at the top of the tab', async () => {
    useSession();
    const wrapper = mount(ContentSourceProcessedTab, { props: { source } });
    wrappers.push(wrapper);
    await flushPromises();
    const bar = wrapper.get('[data-source-filter-bar]');
    expect(bar.find('[role="group"][aria-label="Filter processed posts"]').exists()).toBe(true);
    expect(bar.element.parentElement!.firstElementChild).toBe(bar.element);
  });

  it('holds the Runs total and filter chips in one bar at the top of the tab', async () => {
    useSession({
      pipelines: ref([]),
      runsOf: () => [],
      runsState: shallowRef('ready'),
      sectionLabel: () => 'Concerts',
      sectionParts: () => ({ name: 'Concerts', locale: 'ru' }),
      retryRuns: vi.fn(),
    });
    const wrapper = mount(ContentSourceRunsTab, { props: { source } });
    wrappers.push(wrapper);
    await flushPromises();
    // The chips' row scrolls sideways inside its own box; the bar that sticks holds it and the run total above it.
    const bar = wrapper.get('[aria-label="Filter runs"]').element.closest('[data-source-filter-bar]')!;
    const refresh = bar.querySelector('button[aria-label="Refresh runs"]')!;
    expect(refresh.textContent!.trim()).toBe('');
    // One strip holds the chips and the count pill with the refresh inside.
    const strip = wrapper.get('[aria-label="Filter runs"]').element.parentElement!.parentElement!;
    expect(strip.contains(refresh)).toBe(true);
    expect(bar.parentElement!.firstElementChild).toBe(bar);
  });
});
