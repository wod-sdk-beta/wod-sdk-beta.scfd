import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wow-two-beta/fe/foundation/results';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { computed, ref, shallowRef } from 'vue';
import { appFramePageKey, type AppFramePageContext } from '@wow-two-beta/fe/presentation/layout';
import type { ScfdConsole, PostSourceTab } from '../src/admin/scfdConsole/ScfdConsole';
import type { PostSourceOverviewModel } from '../src/contracts';
import PostSourceRunsTab from '../src/admin/scfdConsole/PostSourceRunsTab.vue';
import PostSourcePanel from '../src/admin/scfdConsole/PostSourcePanel.vue';

/*
 * The sticky stack's spacing (conventions `bannerCard.md` § Sticky stack spacing), read from the classes the way
 * Tailwind applies them: a spacing step is 4px, a `phone:` class overrides the base on a phone (375px wide), and
 * `not-phone:`, `desktop:` and `in-data-page-locked:` classes apply on a desktop (1280px wide, the page locked).
 */

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../src/admin/scfdConsole/ScfdConsole')>()),
  useScfdConsole: () => session,
}));
const wrappers: VueWrapper[] = [];
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

type Device = 'phone' | 'desktop';

/** Whether a class's variant applies to `el` on the device. @internal */
function applies(variant: string, el: Element, device: Device) {
  if (!variant) return true;
  if (variant === 'phone:') return device === 'phone';
  if (['not-phone:', 'desktop:', 'in-data-page-locked:'].includes(variant)) return device === 'desktop';
  if (variant === 'has-[[data-source-filter-bar]]:') return el.querySelector('[data-source-filter-bar]') !== null;
  return false;
}

/**
 * The px a spacing utility gives `el` on the device. `names` lists the utilities that set the side, the most
 * specific first (`pt`, `py`, `p`); a variant that applies beats the base, and a specific name beats a general one.
 */
function spacing(el: Element, device: Device, ...names: string[]) {
  let value = 0;
  let rank = -1;
  for (const name of Array.from(el.classList)) {
    const match = /^(.*:)?(-?)([a-z]+)-(\d+(?:\.\d+)?)$/.exec(name);
    if (!match) continue;
    const [, variant = '', negative, utility = '', steps = '0'] = match;
    const index = names.indexOf(utility);
    if (index < 0 || !applies(variant, el, device)) continue;
    const order = (variant ? 10 : 0) + (names.length - index);
    if (order > rank) {
      rank = order;
      value = (negative ? -4 : 4) * Number(steps);
    }
  }
  return value;
}
const paddingTop = (el: Element, device: Device) => spacing(el, device, 'pt', 'py', 'p');
const paddingBottom = (el: Element, device: Device) => spacing(el, device, 'pb', 'py', 'p');
const marginTop = (el: Element, device: Device) => spacing(el, device, 'mt', 'my', 'm');
const marginBottom = (el: Element, device: Device) => spacing(el, device, 'mb', 'my', 'm');
const gap = (el: Element, device: Device) => spacing(el, device, 'gap-y', 'gap');

const source = {
  postSourceId: 'source-1',
  name: 'Afisha.uz',
  key: 'www_afisha_uz',
  type: 'web',
  url: 'https://www.afisha.uz/',
  readMethod: 'page',
  postCount: 88,
  processedCount: 12,
  sections: [],
  newPostsDaily: [],
} as unknown as PostSourceOverviewModel;

function useSession() {
  session = {
    overviewState: ref('ready'),
    navigation: shallowRef({ href: () => '/', go: vi.fn() }),
    canOperate: ref(true),
    can: () => true,
    canReadProcessed: ref(true),
    client: shallowRef({ pipelineStages: true }),
    overviewOf: () => source,
    postSourceOf: () => undefined,
    refresh: vi.fn(),
    sectionLabel: () => 'Concerts',
    sectionParts: () => ({ name: 'Concerts', locale: 'ru' }),
    queryPostSourcePosts: vi.fn().mockResolvedValue(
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
    queryPostSourceProcessed: vi
      .fn()
      .mockResolvedValue(ResultExtensions.ok({ items: [], matched: 0, total: 0, facets: [] })),
    pipelines: ref([]),
    runsOf: () => [],
    runStateOf: () => 'ready',
    retryRuns: vi.fn(),
  } as unknown as ScfdConsole;
}

/** The frame's page context: locked on a desktop, not on a phone. */
function frameOf(device: Device): AppFramePageContext {
  return {
    isLocked: computed(() => device === 'desktop'),
    endClass: computed(() => 'pb-3 sm:pb-6 xl:pb-8'),
    register: () => () => undefined,
  };
}

/** The source page on a tab; Posts and Processed render for real, every other tab is a stub. */
async function mountPanel(tab: PostSourceTab, device: Device) {
  useSession();
  const wrapper = mount(PostSourcePanel, {
    props: { postSourceId: 'source-1', tab, view: 'rows' },
    attachTo: document.body,
    global: {
      stubs: {
        PostSourceHeader: true,
        PostSourceOverviewTab: true,
        PostSourcePipelinesTab: true,
        PostSourceRunsTab: true,
        PostSourceSettingsTab: true,
      },
      provide: { [appFramePageKey as symbol]: frameOf(device) },
    },
  });
  wrappers.push(wrapper);
  await flushPromises();
  const part = (selector: string) => wrapper.get(selector).element;
  return {
    root: part('[data-locked-head-layout]'),
    head: part('[data-locked-head]'),
    tabRow: part('[data-source-tab-row]'),
    body: part('[data-locked-body]'),
    region: part('[data-source-region]'),
    bar: wrapper.find('[data-source-filter-bar]').exists() ? part('[data-source-filter-bar]') : undefined,
  };
}

/** The space from the tab strip's border to the top of the region's content, at rest. */
function borderToRegion(page: Awaited<ReturnType<typeof mountPanel>>, device: Device) {
  // On a phone the head's box dissolves and the tab row is the root's row; from tablets up the head is, and it ends
  // where the tab row does.
  const headEnd = device === 'phone' ? 0 : paddingBottom(page.head, device) + marginBottom(page.head, device);
  return (
    paddingBottom(page.tabRow, device) +
    marginBottom(page.tabRow, device) +
    headEnd +
    gap(page.root, device) +
    marginTop(page.body, device) +
    paddingTop(page.body, device) +
    paddingTop(page.region, device)
  );
}

describe('the sticky stack spacing', () => {
  it.each(['phone', 'desktop'] as const)(
    'ends the tab row at its border with no band under it (%s)',
    async (device) => {
      const page = await mountPanel('overview', device);
      expect(paddingBottom(page.tabRow, device)).toBe(0);
      expect(marginBottom(page.tabRow, device)).toBe(0);
      // The body starts right at the border, so nothing between the tabs and the content stays put while it scrolls.
      expect(gap(page.root, device) + marginTop(page.body, device)).toBe(0);
      expect(paddingTop(page.body, device)).toBe(0);
    },
  );

  it.each(['phone', 'desktop'] as const)(
    'gives a tab with nothing sticky under the tabs 20px that scrolls away with it (%s)',
    async (device) => {
      for (const tab of ['overview', 'pipelines', 'runs', 'settings'] as const) {
        const page = await mountPanel(tab, device);
        expect(page.bar).toBeUndefined();
        expect(borderToRegion(page, device)).toBe(20);
        // The 20px is the region's own padding, inside the scrolling content, never a band that pins.
        expect(paddingTop(page.region, device)).toBe(20);
      }
    },
  );

  it.each([
    ['posts', 'phone'],
    ['posts', 'desktop'],
    ['processed', 'phone'],
    ['processed', 'desktop'],
  ] as const)('keeps 12px above and below the %s filter bar at rest and while pinned (%s)', async (tab, device) => {
    const page = await mountPanel(tab, device);
    const bar = page.bar!;
    const column = bar.parentElement!;
    // At rest: the bar starts at the tab border, its own fill holding the space above its controls.
    expect(borderToRegion(page, device)).toBe(0);
    expect(paddingTop(bar, device)).toBe(12);
    // At rest below: its fill, then its margin cancelling the tab column's gap, so the first row starts at its edge.
    expect(paddingBottom(bar, device) + marginBottom(bar, device) + gap(column, device)).toBe(12);
    // Pinned: it sticks right under the border (at the body's top from tablets up, the tab row's height on a phone),
    // and rows scroll under its fill, so the space is its padding alone on both sides.
    expect(bar.classList).toContain('top-0');
    expect(bar.classList).toContain('phone:top-(--source-tabs-height)');
    expect(bar.classList).toContain('bg-background');
    expect(paddingTop(bar, device)).toBe(paddingBottom(bar, device));
  });

  it('keeps the Runs filter bar’s 12px below it at rest, as on Posts', async () => {
    useSession();
    const wrapper = mount(PostSourceRunsTab, { props: { source } });
    wrappers.push(wrapper);
    await flushPromises();
    const bar = wrapper.get('[data-source-filter-bar]').element;
    for (const device of ['phone', 'desktop'] as const) {
      expect(paddingTop(bar, device)).toBe(12);
      expect(paddingBottom(bar, device) + marginBottom(bar, device) + gap(bar.parentElement!, device)).toBe(12);
    }
  });
});
