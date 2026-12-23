import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { computed, ref, shallowRef } from 'vue';
import { appFramePageKey, type AppFramePageContext } from '@wod-sdk-beta/fe/presentation/layout';
import type { ScfdConsole, ContentSourceTab } from '../src/admin/scfdConsole/ScfdConsole';
import type { ContentSourceOverviewModel } from '../src/contracts';
import ContentSourceRunsTab from '../src/admin/scfdConsole/ContentSourceRunsTab.vue';
import ContentSourcePanel from '../src/admin/scfdConsole/ContentSourcePanel.vue';
import ContentSourcePostsTab from '../src/admin/scfdConsole/ContentSourcePostsTab.vue';
import ContentSourceProcessedTab from '../src/admin/scfdConsole/ContentSourceProcessedTab.vue';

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

/** The filter bar sticks at the top of the tab's region, and under the tab row's measured height on a phone. */
const FilterBarClasses = [
  'sticky',
  'top-0',
  'phone:top-(--source-tabs-height)',
  'z-sticky',
  'bg-background',
  'surface-ambient',
];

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

/** Every element between `from` and `to`, both left out. */
function ancestorsBetween(from: Element, to: Element) {
  const found: HTMLElement[] = [];
  for (let el = from.parentElement; el && el !== to; el = el.parentElement) found.push(el);
  return found;
}

/** A class or inline style that makes an element clip or scroll, on every device or on a phone. */
function clips(el: HTMLElement) {
  return (
    Array.from(el.classList).some((name) => /^(phone:)?overflow(-[xy])?-(hidden|clip|auto|scroll)$/.test(name)) ||
    /^(hidden|clip|auto|scroll)$/.test(el.style.overflow)
  );
}

/** Calls each observer back once, with the element it observes, as a browser does on `observe`. */
class InstantResizeObserver {
  constructor(private readonly callback: ResizeObserverCallback) {}
  observe(target: Element) {
    queueMicrotask(() => this.callback([{ target } as ResizeObserverEntry], this as unknown as ResizeObserver));
  }
  unobserve() {}
  disconnect() {}
}

/** Draws the tab row at the given height; every other element has no height. */
function stubHeights(tabRow: number) {
  vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
    const height = this.hasAttribute('data-source-tab-row') ? tabRow : 0;
    return { height, width: 0, top: 0, left: 0, right: 0, bottom: height, x: 0, y: 0 } as DOMRect;
  });
}

describe('source page locked head', () => {
  afterEach(() => vi.restoreAllMocks());

  it('puts the banner and the tabs in the layout head and the open tab in its body, with no fill', async () => {
    const wrapper = await mountPanel('posts');
    const head = wrapper.get('[data-locked-head]');
    for (const name of head.classes()) expect(name).not.toMatch(/^(sticky|bg-|surface-|top-)/);
    expect(head.find('content-source-header-stub').exists()).toBe(true);
    expect(head.find('[role="tablist"]').exists()).toBe(true);
    expect(head.find('[role="tabpanel"]').exists()).toBe(false);
    expect(wrapper.get('[data-locked-body]').find('[role="tabpanel"]').exists()).toBe(true);
    // While the frame locks the page it takes the height the column leaves, and keeps the console's page end inside.
    expect(wrapper.get('[data-source-page]').classes()).toEqual(
      expect.arrayContaining(['in-data-page-locked:min-h-0', 'in-data-page-locked:flex-1']),
    );
    expect(wrapper.get('[role="tabpanel"]').classes()).toContain('in-data-page-locked:pb-10');
  });

  it('scrolls the open tab in the layout body while the frame locks the page', async () => {
    const wrapper = await mountPanel('posts', undefined, frameOf(true));
    const body = wrapper.get('[data-locked-body]');
    expect(body.attributes()).toHaveProperty('data-scroll-region');
    expect(body.classes()).toEqual(
      expect.arrayContaining(['overflow-y-auto', 'min-h-0', 'flex-1', 'in-data-page-locked:overscroll-y-contain']),
    );
    expect(wrapper.get('[data-locked-head]').classes()).toContain('shrink-0');
    // The page measures nothing: no inline height or end space of its own.
    expect(wrapper.get('[data-source-page]').attributes('style') ?? '').not.toMatch(/--source-page/);
  });

  it('on a phone dissolves the head, so the banner scrolls away and the tab row sticks alone', async () => {
    const wrapper = await mountPanel('posts', undefined, frameOf(false));
    const head = wrapper.get('[data-locked-head]');
    const row = wrapper.get('[data-source-tab-row]');
    expect(head.classes()).toContain('phone:contents');
    expect(row.classes()).toEqual(
      expect.arrayContaining([
        'phone:sticky',
        'phone:top-0',
        'phone:z-sticky',
        'phone:bg-background',
        'phone:surface-ambient',
      ]),
    );
    // From tablets up the row rides inside the locked head, with no fill and no pin of its own.
    for (const name of row.classes()) expect(name).not.toMatch(/^(sticky|bg-|surface-)/);
    expect(row.find('[role="tablist"]').exists()).toBe(true);
    expect(row.find('content-source-header-stub').exists()).toBe(false);
    // Unlocked, nothing in the page scrolls, so the page scrolls in the frame as before.
    const body = wrapper.get('[data-locked-body]');
    expect(body.attributes()).not.toHaveProperty('data-scroll-region');
    for (const name of [...body.classes(), ...wrapper.get('[role="tabpanel"]').classes()])
      expect(name).not.toMatch(/^overflow/);
  });

  it('keeps every ancestor of the head and of the open tab’s filter bar free of clipping on a phone', async () => {
    const wrapper = await mountPanel('processed', 'processed');
    const head = wrapper.get('[data-locked-head]').element;
    const filters = wrapper.get('[data-source-filter-bar]');
    expect(filters.find('[role="group"][aria-label="Filter processed posts"]').exists()).toBe(true);
    expect(filters.classes()).toEqual(expect.arrayContaining(FilterBarClasses));
    const between = [...ancestorsBetween(head, document.body), ...ancestorsBetween(filters.element, wrapper.element)];
    expect(between.length).toBeGreaterThan(2);
    expect(between.filter(clips).map((el) => el.className)).toEqual([]);
  });

  it('measures the tab row into the offset a phone’s filter bars stick under', async () => {
    vi.stubGlobal('ResizeObserver', InstantResizeObserver);
    stubHeights(64);
    const wrapper = await mountPanel('posts');
    const page = wrapper.get('[data-source-page]').element as HTMLElement;
    expect(page.style.getPropertyValue('--source-tabs-height')).toBe('64px');
  });
});

describe('source tab filter bars', () => {
  it('pins the Posts filter bar at the top of the region', async () => {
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
    expect(Array.from(bar.classList)).toEqual(expect.arrayContaining(FilterBarClasses));
    expect(bar.hasAttribute('data-source-filter-bar')).toBe(true);
    expect(bar.parentElement!.firstElementChild).toBe(bar);
    expect(bar.querySelector('input')).not.toBeNull();
  });

  it('pins the Processed filter bar at the top of the region', async () => {
    useSession();
    const wrapper = mount(ContentSourceProcessedTab, { props: { source } });
    wrappers.push(wrapper);
    await flushPromises();
    const bar = wrapper.get('[data-source-filter-bar]');
    expect(bar.find('[role="group"][aria-label="Filter processed posts"]').exists()).toBe(true);
    expect(bar.classes()).toEqual(expect.arrayContaining(FilterBarClasses));
    expect(bar.attributes()).toHaveProperty('data-source-filter-bar');
    expect(bar.element.parentElement!.firstElementChild).toBe(bar.element);
  });

  it('pins the Runs total and filter chips as one bar at the top of the region', async () => {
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
    expect(Array.from(bar.classList)).toEqual(expect.arrayContaining(FilterBarClasses));
    expect(bar.hasAttribute('data-source-filter-bar')).toBe(true);
    const refresh = bar.querySelector('button[aria-label="Refresh runs"]')!;
    expect(refresh.textContent!.trim()).toBe('');
    // One strip on desktop: chips, then the count pill with the refresh inside, at the row's end.
    const strip = wrapper.get('[aria-label="Filter runs"]').element.parentElement!.parentElement!;
    expect(strip.classList.contains('desktop:flex-nowrap')).toBe(true);
    expect(strip.contains(refresh)).toBe(true);
    expect(bar.parentElement!.firstElementChild).toBe(bar);
  });
});
