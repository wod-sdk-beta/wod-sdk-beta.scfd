import { mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref, shallowRef } from 'vue';
import { Card } from '@wod-sdk-beta/fe/presentation/display';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import { ChoicePicker } from '../src/to-extract/presentation/forms/choicePicker';
import ContentSourceSettingsTab from '../src/admin/scfdConsole/ContentSourceSettingsTab.vue';
import { ReadState } from '../src/admin/scfdConsole/ReadState';
import type { ContentSourceHealthModel, ContentSourceOverviewModel } from '../src/contracts';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const wrappers: VueWrapper[] = [];
const scopes = ref<readonly string[]>([]);
const source: ContentSourceOverviewModel = {
  contentSourceId: 'olx',
  isAvailable: true,
  name: 'OLX Uzbekistan',
  key: 'www_olx_uz',
  platformInstanceType: 'other',
  url: 'https://www.olx.uz/',
  readMethod: 'page',
  status: 'healthy',
  contentSourceStatus: 'active',
  newPostsDaily: [],
  sections: [],
  health: { hostKey: 'www.olx.uz', minDelayMs: 5000, consecutiveFailures: 0 },
};

beforeEach(() => {
  scopes.value = ['sources:manage', 'pipelines:manage'];
  session = {
    client: shallowRef({}),
    canOperate: ref(true),
    can: (scope: string) => scopes.value.includes(scope),
    pending: ref(false),
    publishers: ref([]),
    capabilities: shallowRef({}),
    capabilityErrors: shallowRef({}),
    pipelines: ref([]),
    sectionsOf: () => [],
    sectionLabel: (id: string) => id,
    canCapture: () => false,
    contentSourceOf: () => ({ modelProcessingModeType: 'off', status: 'active' }),
    publisherOf: () => ({ id: 'group-1', name: 'Afisha' }),
  } as unknown as ScfdConsole;
});

afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

function mountSettings(health: Partial<ContentSourceHealthModel> = {}) {
  const wrapper = mount(ContentSourceSettingsTab, {
    props: { source: { ...source, health: { ...source.health, ...health } } },
  });
  wrappers.push(wrapper);
  return wrapper;
}

describe('settings layout', () => {
  it('puts Sections in the main column and stacks Reading and Publisher in a 22rem side column from 5xl', () => {
    const wrapper = mountSettings();
    const grid = wrapper.get('[data-settings-grid]');
    expect(grid.element.parentElement!.classList).toContain('@container/settings');
    expect(grid.classes()).toEqual(
      expect.arrayContaining(['grid', 'items-start', '@5xl/settings:grid-cols-[minmax(0,1fr)_22rem]']),
    );
    const [main, side] = Array.from(grid.element.children);
    expect(main!.getAttribute('aria-label')).toBe('Sections');
    expect(side!.tagName).toBe('ASIDE');
    const aside = grid.get('aside');
    // Narrow the two short panels share a row; beside the sections they stack in one column.
    expect(aside.classes()).toEqual(expect.arrayContaining(['@2xl/settings:grid-cols-2', '@5xl/settings:grid-cols-1']));
    expect(Array.from(aside.element.children).map((panel) => panel.getAttribute('aria-label'))).toEqual([
      'Reading',
      'Publisher',
    ]);
    expect(wrapper.html()).not.toContain('@min-[54rem]');
  });

  it('keeps one column with no empty side track when only the source panels show', () => {
    scopes.value = ['sources:manage'];
    const wrapper = mountSettings();
    const grid = wrapper.get('[data-settings-grid]');
    expect(wrapper.find('[aria-label="Sections"]').exists()).toBe(false);
    expect(grid.classes().some((name) => name.startsWith('@5xl/'))).toBe(false);
    expect(grid.get('aside').classes()).toContain('@2xl/settings:grid-cols-2');
    expect(grid.get('aside').classes()).not.toContain('@5xl/settings:grid-cols-1');
  });

  it('pads every panel through the SDK Card content step, never a padding class of its own', () => {
    const wrapper = mountSettings();
    const cards = wrapper.findAllComponents(Card);
    expect(cards.map((card) => card.attributes('aria-label'))).toEqual(['Sections', 'Reading', 'Publisher']);
    for (const card of cards) {
      expect(card.props()).toMatchObject({ padding: 'xl', radius: '2xl' });
      expect(card.attributes('role')).toBe('region');
      expect(String(card.vm.$attrs.class)).not.toMatch(/(^|\s)(sm:)?p[xyts]?-\d/);
    }
  });
});

describe('settings read-only source facts', () => {
  it('offers no control for the source switch, model processing, publisher or name', () => {
    const wrapper = mount(ContentSourceSettingsTab, {
      props: { source: { ...source, contentSourceStatus: 'active' } },
    });
    wrappers.push(wrapper);
    const panels = wrapper.get('aside');
    expect(panels.find('[role="switch"], input[type="checkbox"], input[type="text"], form').exists()).toBe(false);
    const pickers = panels
      .findAllComponents(ChoicePicker)
      .map((picker: { props: () => unknown }) => (picker.props() as { label: string }).label);
    expect(pickers).toEqual(['Reading pace']);
    expect(wrapper.get('[data-setting="source-state"]').text()).toBe('Enabled');
    expect(wrapper.get('[data-setting="model-processing"]').text()).toBe('Off');
    expect(wrapper.get('[data-setting="publisher"]').text()).toBe('Afisha');
    expect(wrapper.get('[data-setting="name"]').text()).toBe(source.name);
    expect(panels.text()).not.toContain('Disabling the source');
  });
});

describe('settings reading facts', () => {
  const fact = (wrapper: VueWrapper, name: string) => wrapper.find(`[aria-label="Reading"] [data-fact="${name}"]`);

  it('shows a running pause, its reason, the failures in a row and the last refusal', () => {
    const wrapper = mountSettings({
      pausedUntil: '2099-06-01T10:00:00Z',
      pauseReasonType: 'rateLimited',
      consecutiveFailures: 3,
      lastRefusal: { at: '2026-11-20T08:00:00Z', outcomeType: 'challenge', message: 'The site asked for a bot check.' },
    });
    const reading = wrapper.get('[aria-label="Reading"]');
    const terms = reading.findAll('dt').map((term) => term.text());
    expect(terms).toEqual(
      expect.arrayContaining(['Paused until', 'Pause reason', 'Failures in a row', 'Last refusal']),
    );
    // The facts follow the pace, before the model processing row.
    expect(terms.indexOf('Paused until')).toBe(terms.indexOf('Reading pace') + 1);
    expect(terms.indexOf('Last refusal')).toBe(terms.indexOf('Model processing') - 1);

    const until = fact(wrapper, 'paused-until');
    expect(until.text()).toContain('2099');
    expect(until.text()).toMatch(/· in \d+ d/);
    expect(until.get('[title]').attributes('title')).toMatch(/2099, \d{2}:\d{2}/);
    expect(fact(wrapper, 'pause-reason').text()).toBe('rate limited');
    expect(fact(wrapper, 'failures-in-a-row').text()).toBe('3');
    const refusal = fact(wrapper, 'last-refusal');
    expect(refusal.text()).toContain('bot check');
    expect(refusal.text()).toContain('20 Nov');
    expect(refusal.text()).toContain('The site asked for a bot check.');
    expect(refusal.get('[title]').attributes('title')).toMatch(/2026, \d{2}:\d{2}/);
    // Raw engine codes never reach the page.
    expect(reading.text()).not.toMatch(/rateLimited|challenge/);
  });

  it('shows none of them for a source read without trouble, nor a pause that already ended', () => {
    const wrapper = mountSettings({ pausedUntil: '2020-01-01T00:00:00Z', pauseReasonType: 'rateLimited' });
    const terms = wrapper
      .get('[aria-label="Reading"]')
      .findAll('dt')
      .map((term) => term.text());
    expect(terms).not.toContain('Paused until');
    expect(terms).not.toContain('Pause reason');
    expect(terms).not.toContain('Failures in a row');
    expect(terms).not.toContain('Last refusal');
    expect(wrapper.find('[data-fact]').exists()).toBe(false);
  });
});

describe('a check the reader no longer lists', () => {
  it('can still be turned off, and offers no other rate', () => {
    session = {
      ...session,
      pipelineState: ref(ReadState.Ready),
      capabilities: shallowRef({ olx: { workTypes: ['capture'], configuration: {} } }),
      sectionsOf: () => [],
      sectionLabel: () => 'Fashion',
      pipelines: ref([
        {
          id: 'fashion',
          contentSourceId: 'olx',
          name: 'Fashion',
          status: 'active',
          scope: {},
          limits: {},
          schedules: [{ type: 'check', modeType: 'interval', every: 'P1D', isEnabled: true }],
        },
      ]),
    } as unknown as ScfdConsole;

    const picker = mountSettings()
      .findAllComponents(ChoicePicker)
      .map((found) => found.props() as { label: string; isDisabled: boolean; choices: { value: string }[] })
      .find(({ label }) => label.endsWith('is checked for changes'))!;

    expect(picker.isDisabled).toBe(false);
    expect(picker.choices.map((choice) => choice.value)).toEqual(['off', 'daily']);
  });
});
