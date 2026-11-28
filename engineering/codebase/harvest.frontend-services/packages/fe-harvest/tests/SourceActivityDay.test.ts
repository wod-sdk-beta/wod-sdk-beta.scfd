import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { ResultExtensions } from '@wow-two-beta/fe/foundation/results';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import type { HarvestConsole } from '../src/admin/harvestConsole/HarvestConsole';
import SourceActivityTab from '../src/admin/harvestConsole/SourceActivityTab.vue';
import SourceOverviewTab from '../src/admin/harvestConsole/SourceOverviewTab.vue';
import type { SourceOverviewModel, SourceRunPage, SourceRunQuery, SourceSummaryModel } from '../src/contracts';

let session: HarvestConsole;
vi.mock('../src/admin/harvestConsole/HarvestConsole', () => ({ useHarvestConsole: () => session }));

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

const source: SourceOverviewModel = {
  sourceId: 'anons',
  name: 'Anons.uz',
  handle: 'anons.uz',
  family: 'site',
  state: 'healthy',
  sourceState: 'active',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'anons.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

const summary: SourceSummaryModel = {
  sourceId: 'anons',
  sections: [],
  attention: [],
  days: [
    { day: '2026-11-20', runs: { discover: 3, harvest: 5, process: 10 }, failed: 1, newPosts: 40 },
    { day: '2026-11-27', runs: { discover: 2 }, failed: 0, newPosts: 4 },
  ],
};

describe('the Overview’s activity grid', () => {
  async function mountOverview() {
    const go = vi.fn();
    session = {
      client: shallowRef({ pipelineStages: {}, getSourceSummary: vi.fn(async () => ResultExtensions.ok(summary)) }),
      containerId: ref('container'),
      localWorkerEnabled: ref(true),
      canOperate: ref(true),
      canWrite: () => true,
      focusedPipelineId: ref(''),
      pipelineOf: () => undefined,
      sectionLabel: (id: string) => id,
      navigation: ref({ href: () => '/sources/anons/activity', go }),
    } as unknown as HarvestConsole;
    const wrapper = mount(SourceOverviewTab, { props: { source }, attachTo: document.body });
    wrappers.push(wrapper);
    await flushPromises();
    return { wrapper, go };
  }

  it('sits after Attention under a plain heading, names each day and totals the window, window first', async () => {
    const { wrapper } = await mountOverview();
    const panels = wrapper.findAll('[data-overview-panel]').map((panel) => panel.attributes('data-overview-panel'));
    expect(panels).toEqual(['attention', 'activity']);
    const grid = wrapper.get('[data-overview-panel="activity"]');
    const heading = grid.get('h2');
    expect(heading.text()).toBe('Activity');
    expect(heading.find('a').exists()).toBe(false);
    expect(heading.find('svg').exists()).toBe(false);
    expect(grid.get('[data-date="2026-11-20"]').attributes('aria-label')).toBe(
      '20 Nov · 3 discover · 5 harvest · 10 process · 1 failed · +40 new',
    );
    expect(grid.find('[data-date="2026-11-20"] [data-mark="cross"]').exists()).toBe(true);
    expect(grid.get('[data-date="2026-11-28"]').attributes('aria-current')).toBe('date');
    expect(grid.findAll('button[data-date]')).toHaveLength(371);
    expect(grid.get('[data-activity-totals]').text()).toBe('53 weeks · 20 runs · 1 failed · 44 new posts');
  });

  it('opens the Activity tab on the chosen day', async () => {
    const { wrapper, go } = await mountOverview();
    await wrapper.get('[data-overview-panel="activity"] [data-date="2026-11-27"]').trigger('click');
    expect(go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'activity', day: '2026-11-27' });
  });
});

describe('the Activity tab on one day', () => {
  async function mountActivity(day?: string) {
    const go = vi.fn();
    const page: SourceRunPage = {
      items: [],
      pageSize: 30,
      totalCount: 0,
      counts: { all: 5, needsAttention: 1, pipelines: [{ pipelineId: 'concerts', all: 5, needsAttention: 1 }] },
    };
    const listSourceRuns = vi.fn<(id: string, query: SourceRunQuery) => Promise<unknown>>(async () =>
      ResultExtensions.ok(page),
    );
    session = {
      client: shallowRef({ listSourceRuns }),
      navigation: shallowRef({ href: () => '/', go }),
      pipelines: ref([]),
      runsOf: () => [],
      sectionLabel: () => 'Concerts',
      sectionParts: () => ({ name: 'Concerts', locale: 'ru' }),
      reportReadFailure: vi.fn(),
      localWorkerEnabled: ref(true),
    } as unknown as HarvestConsole;
    const wrapper = mount(SourceActivityTab, { props: { source, ...(day ? { day } : {}) }, attachTo: document.body });
    wrappers.push(wrapper);
    await flushPromises();
    return { wrapper, go, listSourceRuns };
  }

  it('reads the runs that finished on the day, beside the chips, and shows the day as a removable tag', async () => {
    const { wrapper, go, listSourceRuns } = await mountActivity('2026-11-20');
    expect(listSourceRuns.mock.calls[0]![1]).toMatchObject({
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
    expect(listSourceRuns.mock.calls.at(-1)![1]).toMatchObject({
      needsAttention: true,
      from: '2026-11-20T00:00:00Z',
      to: '2026-11-21T00:00:00Z',
    });

    await tag.get('button').trigger('click');
    expect(go).toHaveBeenCalledWith({ kind: 'source', id: 'anons', tab: 'activity' });
  });

  it('reads every day without one, and ignores a malformed day', async () => {
    for (const day of [undefined, '2026-02-30']) {
      const { wrapper, listSourceRuns } = await mountActivity(day);
      expect(listSourceRuns.mock.calls[0]![1]).not.toHaveProperty('from');
      expect(wrapper.find('[data-activity-day]').exists()).toBe(false);
    }
  });
});
