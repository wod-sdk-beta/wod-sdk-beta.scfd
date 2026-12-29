import { mount } from '@vue/test-utils';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import ContentSourceHeader from '../src/admin/scfdConsole/ContentSourceHeader.vue';
import { ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';
import type { ContentSourceOverviewModel } from '../src/contracts';
import { spokenText } from './SpokenText';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  vi.useRealTimers();
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

/** Afisha.uz, read as a site, in the group the console files it under. */
const source = {
  contentSourceId: 'source-1',
  isAvailable: true,
  name: 'Afisha.uz',
  key: 'www_afisha_uz',
  platformInstanceType: 'other',
  url: 'https://www.afisha.uz/',
  readMethod: 'page',
  contentPublisherId: 'group-1',
  status: 'healthy',
  contentSourceStatus: 'active',
  health: { hostKey: 'www.afisha.uz', minDelayMs: 5000, consecutiveFailures: 0 },
  sections: [],
  newPostsDaily: [],
} as unknown as ContentSourceOverviewModel;

function mountHeader({
  group = { id: 'group-1', name: 'Afisha Uzbekistan' } as { id: string; name: string },
  operator = true,
  platformInstanceType = 'other',
  shown = {} as Partial<ContentSourceOverviewModel>,
  overviews = [] as Partial<ContentSourceOverviewModel>[],
  pipelines = [] as unknown[],
} = {}) {
  const session = {
    pending: ref(false),
    canOperate: ref(operator),
    can: () => true,
    publisherOf: () => group,
    overviews: ref(overviews),
    pipelines: ref(pipelines),
    pipelineState: ref('ready'),
    runs: ref([]),
    capabilities: ref({}),
    capabilityErrors: ref({}),
    openCapabilities: () => () => undefined,
    client: ref(undefined),
    contentSourceOf: () => undefined,
    navigation: ref({ href: () => '/sources?group=group-1', go: vi.fn() }),
    collectNow: vi.fn(async () => true),
    stopContentSourceRuns: vi.fn(async () => true),
  };
  const wrapper = mount(ContentSourceHeader, {
    props: { source: { ...source, platformInstanceType, ...shown } as ContentSourceOverviewModel },
    global: { provide: { [ScfdConsoleKey as symbol]: session } },
  });
  wrappers.push(wrapper);
  return { wrapper, session };
}

/** The column of the last collection over the run control. */
function strip(wrapper: ReturnType<typeof mount>) {
  return wrapper.get('[data-source-strip]');
}

describe('source header layout', () => {
  it('shows no group pill: the breadcrumb names the group', () => {
    const { wrapper } = mountHeader();
    expect(wrapper.find('header a:not([data-source-home])').exists()).toBe(false);
    const tooltips = wrapper.findAllComponents(Tooltip).map((tooltip) => tooltip.props('content'));
    expect(tooltips.some((content) => String(content).startsWith('All sources of'))).toBe(false);
  });

  it('draws no timing pills: the two controls carry the last and next runs, the type named in the state line', () => {
    const { wrapper } = mountHeader({ shown: { newPostsDaily: [1, 2, 3, 4, 5, 6, 7] } });
    expect(wrapper.find('[data-source-metadata]').exists()).toBe(false);
    expect(wrapper.find('[aria-label="Collection timing"]').exists()).toBe(false);
    expect(wrapper.find('[data-variant]').exists()).toBe(false);
    expect(strip(wrapper).text()).not.toContain('Website');
    expect(spokenText(wrapper.get('[data-source-state]').element)).toMatch(/^Website · /);
  });

  it('lays out the identity, the trend, then the last collection beside the run control', () => {
    const { wrapper } = mountHeader({ shown: { newPostsDaily: [1, 2, 3, 4, 5, 6, 7] } });
    const [identity, trend, controls] = Array.from(wrapper.get('header > div').element.children);
    expect(identity!.querySelector('h1')).not.toBeNull();
    expect(trend!.hasAttribute('data-source-trend')).toBe(true);
    expect(controls!.hasAttribute('data-source-strip')).toBe(true);
    const reading = controls!.querySelector(':scope > [data-source-reading]')!;
    expect(reading.nextElementSibling!.querySelector('[data-source-run]')).not.toBeNull();
  });

  it('shows the avatar with no badge', () => {
    const { wrapper } = mountHeader();
    expect(wrapper.find('[data-source-avatar]').exists()).toBe(true);
    expect(wrapper.find('[data-channel]').exists()).toBe(false);
    expect(wrapper.find('[data-read-method]').exists()).toBe(false);
  });

  it('draws no type watermark: the breadcrumb shows the type, the state line names it for screen readers', () => {
    for (const platformInstanceType of ['other', 'telegram'] as const) {
      const { wrapper } = mountHeader({ platformInstanceType });
      expect(wrapper.find('[data-source-watermark]').exists()).toBe(false);
    }
  });

  it('shows the brand favicon of a website in its group, else the group initial', () => {
    const brand = 'https://www.afisha.uz/favicon.ico';
    const overviews = [
      {
        contentSourceId: 'other',
        contentPublisherId: 'group-2',
        platformInstanceType: 'other',
        faviconUrl: 'https://other.example/favicon.ico',
      },
      {
        contentSourceId: 'channel',
        contentPublisherId: 'group-1',
        platformInstanceType: 'telegram',
        faviconUrl: 'https://t.me/favicon.ico',
      },
      { contentSourceId: 'site', contentPublisherId: 'group-1', platformInstanceType: 'other', faviconUrl: brand },
    ] as Partial<ContentSourceOverviewModel>[];
    const branded = mountHeader({ platformInstanceType: 'telegram', overviews }).wrapper;
    expect(branded.get('[data-source-avatar] img').attributes('src')).toBe(brand);
    expect(branded.find('[data-channel]').exists()).toBe(false);

    const plain = mountHeader({ platformInstanceType: 'telegram' }).wrapper;
    expect(plain.find('[data-source-avatar] img').exists()).toBe(false);
    expect(plain.get('[data-source-avatar]').text()).toBe('A');
  });

  it('shows the name, its title holding the full name, with the state under it', () => {
    const { wrapper } = mountHeader();
    const heading = wrapper.get('h1');
    expect(heading.attributes('title')).toBe('Afisha.uz');
    expect(heading.text()).toBe('Afisha.uz');
    expect(heading.find('[data-variant]').exists()).toBe(false);
    const state = wrapper.get('[data-source-state]');
    expect(state.text()).toBe('Website · Idle');
    expect(state.attributes('data-tone')).toBeUndefined();

    const attention = mountHeader({ shown: { status: 'needsAttention' } }).wrapper.get('[data-source-state]');
    expect(attention.text()).toBe('Website · Needs attention');
    expect(attention.attributes('data-tone')).toBe('warning');
  });
});

describe('source header week trend', () => {
  it('shows the last 7 days of new posts as bars, labelled by the 7-day total over "last 7 days"', () => {
    const daily = [9, 9, 9, 9, 9, 9, 9, 1, 0, 2, 3, 0, 4, 1200];
    const total = daily.slice(-7).reduce((sum, value) => sum + value, 0);
    const { wrapper } = mountHeader({ shown: { newPostsDaily: daily } });
    const trend = wrapper.get('header > div > [data-source-trend]');
    expect(trend.get('[role="slider"]').attributes('aria-label')).toBe(`New posts over 7 days, ${total} in all`);
    expect(trend.findAll('[data-day]')).toHaveLength(7);
    const label = trend.get('[data-source-trend-label]');
    expect(label.attributes('aria-hidden')).toBe('true');
    const [count, caption] = label.findAll('span');
    expect(count!.text()).toBe(new Intl.NumberFormat('en-GB').format(total));
    expect(caption!.text()).toBe('last 7 days');
    expect(trend.text()).not.toMatch(/\bnew\b/);
  });

  it('sizes the bars to the 40px avatar', () => {
    const { wrapper } = mountHeader({ shown: { newPostsDaily: [1, 2, 3, 4, 5, 6, 7] } });
    const days = wrapper.get('[data-source-trend]').findAll('[data-day]');
    for (const day of days) expect(day.attributes('style')).toContain('height: 40px');
    expect(days[6]!.get('span').attributes('style')).toContain('height: 40px');
  });

  it('leaves the trend out without daily counts', () => {
    const { wrapper } = mountHeader({ shown: { newPostsDaily: [] } });
    expect(wrapper.find('[data-source-trend]').exists()).toBe(false);
  });
});

describe('source header controls', () => {
  it('ends the header in the last collection and the run control at every width', () => {
    const { wrapper } = mountHeader();
    const column = strip(wrapper);
    expect(column.element.parentElement).toBe(wrapper.get('header > div').element);
    expect(column.element.nextElementSibling).toBeNull();
    expect(column.find('a').exists()).toBe(false);
    expect(column.findAll('button').map((control) => control.attributes('aria-label'))).toEqual(['Collect now']);
  });

  it('makes the avatar the link to the site, with an open-external overlay over the tile', () => {
    const { wrapper } = mountHeader();
    const home = wrapper.get('[data-source-home]');
    expect(home.element.tagName).toBe('A');
    expect(home.attributes()).toMatchObject({
      href: 'https://www.afisha.uz/',
      target: '_blank',
      rel: 'noopener noreferrer',
      'aria-label': 'Open the site',
    });
    expect(home.find('[data-source-avatar] [data-source-home-overlay]').exists()).toBe(true);
    expect(home.get('[data-source-home-overlay] svg').attributes('aria-hidden')).toBe('true');
    const tooltips = wrapper.findAllComponents(Tooltip).map((tooltip) => tooltip.props('content'));
    expect(tooltips).toContain('Open the site');
  });

  it('labels the avatar link "Open source" for a source that is not a website', () => {
    const { wrapper } = mountHeader({ platformInstanceType: 'telegram', shown: { url: 'https://t.me/afisha_uz' } });
    const home = wrapper.get('[data-source-home]');
    expect(home.attributes()).toMatchObject({
      href: 'https://t.me/afisha_uz',
      target: '_blank',
      rel: 'noopener noreferrer',
      'aria-label': 'Open source',
    });
    const tooltips = wrapper.findAllComponents(Tooltip).map((tooltip) => tooltip.props('content'));
    expect(tooltips).toContain('Open source');
  });

  it('shows a plain avatar for a source with no site URL', () => {
    const { wrapper } = mountHeader({ shown: { url: 'not a url' } });
    expect(wrapper.find('[data-source-home]').exists()).toBe(false);
    expect(wrapper.find('[data-source-home-overlay]').exists()).toBe(false);
    expect(wrapper.find('[data-source-avatar]').exists()).toBe(true);
  });

  it('says a source does not answer as text, with no switch to turn it on', async () => {
    const { wrapper } = mountHeader();
    await wrapper.setProps({ source: { ...source, contentSourceStatus: 'unavailable' } as ContentSourceOverviewModel });
    expect(strip(wrapper).find('[role="switch"]').exists()).toBe(false);
    expect(wrapper.get('[data-source-state]').text()).toBe('Website · Unavailable');
  });

  it('runs a collection from the run control', async () => {
    const { wrapper, session } = mountHeader({
      pipelines: [{ id: 'pipeline-1', contentSourceId: 'source-1', status: 'active', schedules: [] }],
      shown: { sections: [{ isPaused: false, isCollecting: true }] } as unknown as Partial<ContentSourceOverviewModel>,
    });
    const collect = strip(wrapper).get('button[aria-label="Collect now"]');
    expect(collect.attributes('disabled')).toBeUndefined();
    await collect.trigger('click');
    expect(session.collectNow).toHaveBeenCalledWith('source-1', expect.objectContaining({ quiet: true }));
  });

  it('draws the run control without an action for a source that cannot be collected by hand', () => {
    const { wrapper } = mountHeader({ platformInstanceType: 'instagram' });
    expect(strip(wrapper).find('button').exists()).toBe(false);
    const run = strip(wrapper).get('[data-source-run]');
    expect(run.element.tagName).toBe('DIV');
    expect(run.attributes('aria-label')).toBeUndefined();
    expect(wrapper.text()).not.toContain('Collect now');
    expect(wrapper.get('[data-source-home]').attributes('aria-label')).toBe('Open source');
  });

  it('draws no control to a viewer who cannot operate, keeping the avatar link', () => {
    const { wrapper } = mountHeader({ operator: false });
    expect(strip(wrapper).find('button').exists()).toBe(false);
    expect(strip(wrapper).get('[data-source-reading]').text()).toContain('no collection yet');
    expect(wrapper.get('[data-source-home]').attributes('aria-label')).toBe('Open the site');
  });

  it("keeps each control's full words in their title", () => {
    const { wrapper } = mountHeader({ operator: false });
    const words = () =>
      strip(wrapper)
        .findAll('[title]')
        .map((span) => span.attributes('title'));
    expect(words()).toEqual(['no collection yet', 'run now']);
  });
});

describe('source header reading health', () => {
  /** The content of the tooltip around the state line. */
  function stateTip(wrapper: ReturnType<typeof mount>) {
    const state = wrapper.get('[data-source-state]').element;
    return wrapper
      .findAllComponents(Tooltip)
      .find((tooltip) => tooltip.findAll('[data-source-state]').some((found) => found.element === state))
      ?.props();
  }

  it('says on the state line why reading is held back and since when: the pause, the refusal and the streak', () => {
    // A fixed midday keeps the +90 min pause on the same day, so the line always says `today`.
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 2, 12, 0, 0));
    const now = Date.now();
    const pausedUntil = new Date(now + 90 * 60_000).toISOString();
    const refusedAt = new Date(now - 20 * 60_000).toISOString();
    const { wrapper } = mountHeader({
      shown: {
        status: 'needsAttention',
        health: {
          hostKey: 'www.afisha.uz',
          minDelayMs: 5000,
          pausedUntil,
          pauseReasonType: 'rateLimited',
          consecutiveFailures: 3,
          lastRefusal: { at: refusedAt, outcomeType: 'challenge' },
        },
      },
    });
    const state = wrapper.get('[data-source-state]');
    expect(state.attributes()).toMatchObject({ tabindex: '0', 'data-source-health': '' });
    const tip = stateTip(wrapper)!;
    expect(tip.isDisabled).toBe(false);
    expect(tip.content).toMatch(
      /^Reading paused until today \d\d:\d\d · rate limited\nThe site refused a read today \d\d:\d\d · bot check\n3 failures in a row$/,
    );
    expect(String(tip.content)).not.toMatch(/host|pipeline|tenant/i);
  });

  it('drops a pause that ended and a refusal a later collection outdates, and then has no tooltip', () => {
    const now = Date.now();
    const { wrapper } = mountHeader({
      shown: {
        lastSuccessfulPostFollowUpCapture: {
          runId: 'run-1',
          pipelineId: 'pipeline-1',
          triggerType: 'schedule',
          status: 'completed',
          at: new Date(now - 5 * 60_000).toISOString(),
          newPosts: 2,
          found: 2,
        },
        health: {
          hostKey: 'www.afisha.uz',
          minDelayMs: 5000,
          pausedUntil: new Date(now - 60_000).toISOString(),
          pauseReasonType: 'rateLimited',
          consecutiveFailures: 0,
          lastRefusal: { at: new Date(now - 60 * 60_000).toISOString(), outcomeType: 'blocked' },
        },
      },
    });
    const state = wrapper.get('[data-source-state]');
    expect(state.attributes('tabindex')).toBeUndefined();
    expect(state.attributes('data-source-health')).toBeUndefined();
    expect(stateTip(wrapper)).toMatchObject({ isDisabled: true, content: '' });
  });
});
