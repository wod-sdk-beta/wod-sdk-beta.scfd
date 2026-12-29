import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import ContentSourceActivityGrid from '../src/admin/scfdConsole/ContentSourceActivityGrid.vue';
import ContentSourceRunsTab from '../src/admin/scfdConsole/ContentSourceRunsTab.vue';
import type {
  ContentSourceOverviewModel,
  ContentSourceRunPage,
  ContentSourceRunQuery,
  ContentSourceSummaryModel,
} from '../src/contracts';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const now = new Date('2026-11-28T12:00:00Z');
const wrappers: VueWrapper[] = [];

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(now);
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.useRealTimers();
});

const source: ContentSourceOverviewModel = {
  contentSourceId: 'anons',
  isAvailable: true,
  name: 'Anons.uz',
  key: 'anons_uz',
  platformInstanceType: 'other',
  url: 'https://anons.uz/',
  readMethod: 'page',
  status: 'healthy',
  contentSourceStatus: 'active',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'anons.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

const summary: ContentSourceSummaryModel = {
  contentSourceId: 'anons',
  sections: [],
  attention: [],
  days: [
    {
      day: '2026-11-20',
      runs: { postPreviewCapture: 3, postFollowUpCapture: 5, postContentProcessing: 10 },
      failed: 1,
      newPosts: 40,
    },
    { day: '2026-11-27', runs: { postPreviewCapture: 2 }, failed: 0, newPosts: 4 },
  ],
};

describe('the Overview’s activity grid', () => {
  /** The grid on its own, as the Overview places it with the summary it read. */
  async function mountOverview(read: ContentSourceSummaryModel = summary) {
    const go = vi.fn();
    session = { navigation: ref({ href: () => '/sources/anons/runs', go }) } as unknown as ScfdConsole;
    const wrapper = mount(ContentSourceActivityGrid, {
      props: { contentSourceId: 'anons', summary: read, state: 'ready', now, retry: vi.fn() },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    return { wrapper, go };
  }

  it('names the same range in its totals and its label, from the first activity or over 53 weeks', async () => {
    for (const [read, totals, label, days] of [
      [
        summary,
        '10 weeks · 20 runs · 1 failed · 44 new posts',
        'Runs and new posts per day, 21 Sept 2026 to 28 Nov 2026',
        69,
      ],
      [
        { ...summary, days: [{ day: '2026-06-01', runs: {}, failed: 0, newPosts: 2 }] },
        '26 weeks · 0 runs · 2 new posts',
        'Runs and new posts per day, 1 Jun 2026 to 28 Nov 2026',
        181,
      ],
      [
        { ...summary, days: [] },
        '53 weeks · 0 runs · 0 new posts',
        'Runs and new posts per day, 23 Nov 2025 to 28 Nov 2026',
        371,
      ],
    ] as const) {
      const { wrapper } = await mountOverview(read);
      expect(wrapper.get('[data-activity-totals]').text()).toBe(totals);
      expect(wrapper.get('[role="group"]').attributes('aria-label')).toBe(label);
      expect(wrapper.findAll('button[data-date]')).toHaveLength(days);
    }
  });

  it('sits under a plain heading, names each day and totals the window, window first', async () => {
    const { wrapper } = await mountOverview();
    const grid = wrapper.get('[data-overview-panel="activity"]');
    const heading = grid.get('h2');
    expect(heading.text()).toBe('Activity');
    expect(heading.find('a').exists()).toBe(false);
    expect(heading.find('svg').exists()).toBe(false);
    expect(grid.get('[data-date="2026-11-20"]').attributes('aria-label')).toBe(
      '20 Nov · 3 post preview capture · 5 post followup capture · 10 post content processing · 1 failed · +40 new',
    );
    expect(grid.find('[data-date="2026-11-20"] [data-mark="cross"]').exists()).toBe(true);
    expect(grid.get('[data-date="2026-11-28"]').attributes('aria-current')).toBe('date');
    expect(grid.findAll('button[data-date]')).toHaveLength(69);
    expect(grid.get('[data-activity-totals]').text()).toBe('10 weeks · 20 runs · 1 failed · 44 new posts');
  });

  it('opens the Runs tab on the chosen day', async () => {
    const { wrapper, go } = await mountOverview();
    await wrapper.get('[data-overview-panel="activity"] [data-date="2026-11-27"]').trigger('click');
    expect(go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'runs', day: '2026-11-27' });
  });

  /** The day's card, teleported to `<body>`. */
  function card() {
    return document.body.querySelector<HTMLElement>('[data-calendar-card]');
  }

  /** A card line's text as it reads, white space collapsed. */
  function lineText(line: Element) {
    return line.textContent?.replace(/\s+/g, ' ').trim();
  }

  it('shows a hovered day’s card, the date over one line per figure, and opens the day on a click', async () => {
    const { wrapper, go } = await mountOverview();
    const day = wrapper.get('[data-overview-panel="activity"] [data-date="2026-11-20"]').element;
    day.dispatchEvent(new PointerEvent('pointerenter', { pointerType: 'mouse' }));
    await flushPromises();
    const shown = card()!;
    expect(shown.getAttribute('role')).toBe('tooltip');
    expect(shown.querySelector('p')?.textContent).toBe('20 Nov');
    const lines = [...shown.querySelectorAll('[data-activity-figure]')];
    expect(lines.map((line) => line.getAttribute('data-activity-figure'))).toEqual([
      'postPreviewCapture',
      'postFollowUpCapture',
      'postContentProcessing',
      'failed',
      'new',
    ]);
    expect(lines.map(lineText)).toEqual([
      '3 post preview capture',
      '5 post followup capture',
      '10 post content processing',
      '1 failed',
      '+40 new',
    ]);
    expect(shown.querySelector('button')).toBeNull();

    day.dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'mouse', bubbles: true }));
    day.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    expect(go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'runs', day: '2026-11-20' });
  });

  it('shows a tapped day’s card without opening it, and its Open button opens the day as a click does', async () => {
    const { wrapper, go } = await mountOverview();
    const day = wrapper.get('[data-overview-panel="activity"] [data-date="2026-11-27"]').element;
    day.dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'touch', bubbles: true }));
    day.dispatchEvent(new PointerEvent('pointerup', { pointerType: 'touch', bubbles: true }));
    day.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    await flushPromises();
    expect(go).not.toHaveBeenCalled();
    const shown = card()!;
    expect(shown.getAttribute('role')).toBe('dialog');
    expect([...shown.querySelectorAll('[data-activity-figure]')].map(lineText)).toEqual([
      '2 post preview capture',
      '+4 new',
    ]);
    const open = [...shown.querySelectorAll('button')].find((button) => button.textContent?.trim() === 'Open')!;
    open.dispatchEvent(new PointerEvent('pointerdown', { pointerType: 'touch', bubbles: true }));
    await flushPromises();
    open.click();
    expect(go).toHaveBeenCalledTimes(1);
    expect(go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'runs', day: '2026-11-27' });
  });
});

describe('the Runs tab on one day', () => {
  async function mountRuns(day?: string, items: ContentSourceRunPage['items'] = []) {
    const go = vi.fn();
    const page: ContentSourceRunPage = {
      items,
      pageSize: 30,
      totalCount: items.length,
      counts: { all: 5, needsAttention: 1, pipelines: [{ pipelineId: 'concerts', all: 5, needsAttention: 1 }] },
    };
    const listContentSourceRuns = vi.fn<(id: string, query: ContentSourceRunQuery) => Promise<unknown>>(async () =>
      ResultExtensions.ok(page),
    );
    session = {
      client: shallowRef({ listContentSourceRuns }),
      navigation: shallowRef({ href: () => '/', go }),
      pipelines: ref([]),
      runsOf: () => [],
      sectionLabel: () => 'Concerts',
      sectionParts: () => ({ name: 'Concerts', locale: 'ru' }),
      reportReadFailure: vi.fn(),
      localWorkerEnabled: ref(true),
    } as unknown as ScfdConsole;
    const wrapper = mount(ContentSourceRunsTab, {
      props: { source, ...(day ? { day } : {}) },
      attachTo: document.body,
    });
    wrappers.push(wrapper);
    await flushPromises();
    return { wrapper, go, listContentSourceRuns };
  }

  it('reads the runs that finished on the day, beside the chips, and shows the day as a removable tag', async () => {
    const { wrapper, go, listContentSourceRuns } = await mountRuns('2026-11-20');
    expect(listContentSourceRuns.mock.calls[0]![1]).toMatchObject({
      from: '2026-11-20T00:00:00Z',
      to: '2026-11-21T00:00:00Z',
    });
    const tag = wrapper.get('[data-activity-day="2026-11-20"]');
    expect(tag.text()).toContain('20 Nov 2026');

    const attention = wrapper
      .findAll('[aria-label="Filter runs"] button')
      .find((button) => button.text().includes('Needs attention'))!;
    await attention.trigger('click');
    await flushPromises();
    expect(listContentSourceRuns.mock.calls.at(-1)![1]).toMatchObject({
      isAttentionNeeded: true,
      from: '2026-11-20T00:00:00Z',
      to: '2026-11-21T00:00:00Z',
    });

    await tag.get('button').trigger('click');
    // Dropping the day keeps the chip.
    expect(go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'runs', filter: 'attention' });
  });

  it('reads every day without one, and ignores a malformed day', async () => {
    for (const day of [undefined, '2026-02-30']) {
      const { wrapper, listContentSourceRuns } = await mountRuns(day);
      expect(listContentSourceRuns.mock.calls[0]![1]).not.toHaveProperty('from');
      expect(wrapper.find('[data-activity-day]').exists()).toBe(false);
    }
  });
});
