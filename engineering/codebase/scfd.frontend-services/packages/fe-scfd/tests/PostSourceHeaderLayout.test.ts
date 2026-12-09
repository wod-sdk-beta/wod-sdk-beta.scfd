import { mount } from '@vue/test-utils';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import PostSourceHeader from '../src/admin/scfdConsole/PostSourceHeader.vue';
import { ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';
import type { PostSourceOverviewModel } from '../src/contracts';

const wrappers: ReturnType<typeof mount>[] = [];
afterEach(() => {
  vi.useRealTimers();
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
});

const wide = '@min-[48rem]/source:';
const narrow = '@max-[20rem]/source:';
const roomy = '@min-[30rem]/source:';
const band = '@min-[34rem]/source:';

/** Afisha.uz, read as a site, in the group the console files it under. */
const source = {
  postSourceId: 'source-1',
  name: 'Afisha.uz',
  key: 'www_afisha_uz',
  type: 'web',
  url: 'https://www.afisha.uz/',
  readMethod: 'page',
  postPublisherId: 'group-1',
  status: 'healthy',
  postSourceStatus: 'active',
  sections: [],
  newPostsDaily: [],
} as unknown as PostSourceOverviewModel;

function mountHeader({
  group = { id: 'group-1', name: 'Afisha Uzbekistan' } as { id: string; name: string },
  operator = true,
  type = 'web',
  shown = {} as Partial<PostSourceOverviewModel>,
  overviews = [] as Partial<PostSourceOverviewModel>[],
  pipelines = [] as unknown[],
} = {}) {
  const session = {
    pending: ref(false),
    canOperate: ref(operator),
    can: () => true,
    publisherOf: () => group,
    overviews: ref(overviews),
    pipelines: ref(pipelines),
    runs: ref([]),
    capabilities: ref({}),
    client: ref(undefined),
    postSourceOf: () => undefined,
    navigation: ref({ href: () => '/sources?group=group-1', go: vi.fn() }),
    setPostSourcePaused: vi.fn(async () => true),
    collectNow: vi.fn(async () => true),
    stopPostSourceRuns: vi.fn(async () => true),
  };
  const wrapper = mount(PostSourceHeader, {
    props: { source: { ...source, type, ...shown } as PostSourceOverviewModel },
    global: { provide: { [ScfdConsoleKey as symbol]: session } },
  });
  wrappers.push(wrapper);
  return { wrapper, session };
}

/** The column of the two controls: the reading switch over the run control. */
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
    expect(wrapper.get('[data-source-state] .sr-only').text()).toBe('Website ·');
  });

  it('insets the header evenly: 16px on all four sides, 12px below a 20rem width, 24px from a 30rem width', () => {
    const { wrapper } = mountHeader();
    const header = wrapper.get('header');
    expect(header.classes()).toContain('@container/source');
    expect(header.classes().filter((name) => /(^|:)p-/.test(name))).toEqual([]);
    expect(wrapper.get('header > div').classes()).toEqual(
      expect.arrayContaining(['p-4', `${narrow}p-3`, `${roomy}p-6`]),
    );
    const padding = wrapper
      .get('header > div')
      .classes()
      .filter((name) => /(^|:)p-/.test(name));
    expect(padding).toEqual(['p-4', `${narrow}p-3`, `${roomy}p-6`]);
  });

  it('shortens the one-row band and the desktop strip: 16px top and bottom from a 34rem width up', () => {
    const { wrapper } = mountHeader();
    const vertical = wrapper
      .get('header > div')
      .classes()
      .filter((name) => /(^|:)py-/.test(name));
    expect(vertical).toEqual([`${band}py-4`]);
    expect(vertical).not.toContain(`${wide}py-6`);
  });

  it('grids identity over the trend with the controls stacked on the right when narrow, one row when wide', () => {
    const { wrapper } = mountHeader({ shown: { newPostsDaily: [1, 2, 3, 4, 5, 6, 7] } });
    const grid = wrapper.get('header > div');
    expect(grid.classes()).toEqual(
      expect.arrayContaining([
        'grid',
        'min-w-0',
        'grid-cols-[minmax(0,1fr)_auto]',
        'items-center',
        `${band}grid-cols-[minmax(0,auto)_minmax(0,1fr)_auto]`,
        `${band}gap-x-8`,
        `${wide}grid-cols-[minmax(0,auto)_auto_minmax(0,1fr)_auto]`,
        `${wide}gap-x-4`,
      ]),
    );
    const [identity, trend, controls] = Array.from(grid.element.children);
    expect(grid.element.children).toHaveLength(3);
    expect(Array.from(identity!.classList)).toEqual(
      expect.arrayContaining(['col-start-1', 'row-start-1', 'flex', 'min-w-0']),
    );

    expect(trend!.hasAttribute('data-source-trend')).toBe(true);
    expect(Array.from(trend!.classList)).toEqual(
      expect.arrayContaining([
        'col-start-1',
        'row-start-2',
        'flex',
        'items-center',
        'self-end',
        'justify-self-start',
        '@max-[14rem]/source:hidden',
        `${band}col-start-2`,
        `${band}row-start-1`,
        `${band}self-center`,
        `${wide}col-start-2`,
        `${wide}row-start-1`,
        `${wide}ms-4`,
        `${wide}self-center`,
      ]),
    );
    expect(Array.from(trend!.classList).filter((name) => name.includes('justify-self-end'))).toEqual([]);

    expect(controls!.hasAttribute('data-source-strip')).toBe(true);
    expect(Array.from(controls!.classList)).toEqual(
      expect.arrayContaining([
        'col-start-2',
        'row-start-1',
        'row-span-2',
        'flex',
        'flex-col',
        'items-stretch',
        'gap-2',
        'min-w-[148px]',
        `${narrow}min-w-[120px]`,
        `${band}col-start-3`,
        `${band}row-start-1`,
        `${band}row-span-1`,
        `${wide}col-start-4`,
        `${wide}row-start-1`,
        `${wide}row-span-1`,
        `${wide}flex-row`,
      ]),
    );
    const slots = Array.from(controls!.children).filter((child) => child.querySelector('[data-knob]'));
    expect(slots.map((slot) => slot.firstElementChild!.hasAttribute('data-source-reading'))).toEqual([true, false]);
    expect(slots[1]!.firstElementChild!.hasAttribute('data-source-run')).toBe(true);
    for (const slot of slots) {
      expect(Array.from(slot.classList)).toEqual(expect.arrayContaining(['flex', 'min-w-0', `${wide}w-40`]));
      expect(slot.firstElementChild!.classList).toContain('w-full');
    }
    for (const element of [grid.element, ...grid.element.querySelectorAll('*')])
      expect(Array.from(element.classList).filter((name) => name.startsWith(narrow))).toEqual(
        element === grid.element ? [`${narrow}p-3`] : element === controls ? [`${narrow}min-w-[120px]`] : [],
      );

    const bandClasses = (element: Element) => Array.from(element.classList).filter((name) => name.startsWith(band));
    expect(bandClasses(identity!)).toEqual([]);
    expect(bandClasses(trend!)).toEqual([`${band}col-start-2`, `${band}row-start-1`, `${band}self-center`]);
    expect(
      Array.from(trend!.classList).filter((name) => name.startsWith(band) && /ms-|justify-self-end/.test(name)),
    ).toEqual([]);
    expect(bandClasses(controls!)).toEqual([`${band}col-start-3`, `${band}row-start-1`, `${band}row-span-1`]);
    for (const element of grid.element.querySelectorAll('*'))
      expect(
        Array.from(element.classList).filter(
          (name) => name.startsWith(band) && /row-span-2|row-start-2|flex-row/.test(name),
        ),
      ).toEqual([]);
    // The band's 16px top and bottom carries on through the desktop strip, so `py-4` has no 48rem override.
    const carried = [`${band}py-4`];
    for (const name of bandClasses(grid.element)
      .concat(bandClasses(trend!), bandClasses(controls!))
      .filter((name) => !carried.includes(name))) {
      const utility = name.slice(band.length).replace(/-[^-]+$/, '');
      const owner = [grid.element, trend!, controls!].find((element) => element.classList.contains(name))!;
      expect(
        Array.from(owner.classList).some(
          (other) => other.startsWith(wide) && other.slice(wide.length).startsWith(utility),
        ),
      ).toBe(true);
    }

    const layoutHacks = /(^|:)(order-|basis-full$|ms-auto$|-mt-4$)/;
    for (const element of grid.element.querySelectorAll('*'))
      expect(Array.from(element.classList).filter((name) => layoutHacks.test(name))).toEqual([]);
  });

  it('shows a 40px avatar with no badge at every width', () => {
    const { wrapper } = mountHeader();
    expect(wrapper.get('[data-source-avatar]').classes()).toContain('size-10');
    expect(wrapper.find('[data-channel]').exists()).toBe(false);
    expect(wrapper.find('[data-read-method]').exists()).toBe(false);
  });

  it('draws no type watermark: the breadcrumb shows the type, the state line names it for screen readers', () => {
    for (const type of ['web', 'telegram'] as const) {
      const { wrapper } = mountHeader({ type });
      expect(wrapper.find('[data-source-watermark]').exists()).toBe(false);
      expect(wrapper.get('header').classes()).not.toContain('relative');
    }
  });

  it('shows the brand favicon of a website in its group, else the group initial', () => {
    const brand = 'https://www.afisha.uz/favicon.ico';
    const overviews = [
      {
        postSourceId: 'other',
        postPublisherId: 'group-2',
        type: 'web',
        faviconUrl: 'https://other.example/favicon.ico',
      },
      {
        postSourceId: 'channel',
        postPublisherId: 'group-1',
        type: 'telegram',
        faviconUrl: 'https://t.me/favicon.ico',
      },
      { postSourceId: 'site', postPublisherId: 'group-1', type: 'web', faviconUrl: brand },
    ] as Partial<PostSourceOverviewModel>[];
    const branded = mountHeader({ type: 'telegram', overviews }).wrapper;
    expect(branded.get('[data-source-avatar] img').attributes('src')).toBe(brand);
    expect(branded.find('[data-channel]').exists()).toBe(false);

    const plain = mountHeader({ type: 'telegram' }).wrapper;
    expect(plain.find('[data-source-avatar] img').exists()).toBe(false);
    expect(plain.get('[data-source-avatar]').text()).toBe('A');
  });

  it('shows the name trimmed to one line at every width, its title holding the full name, with the state under it', () => {
    const { wrapper } = mountHeader();
    const heading = wrapper.get('h1');
    expect(heading.attributes('title')).toBe('Afisha.uz');
    expect(heading.text()).toBe('Afisha.uz');
    expect(heading.classes()).toEqual(expect.arrayContaining(['truncate', 'text-lg', 'leading-6', 'font-semibold']));
    expect(heading.find('[data-variant]').exists()).toBe(false);
    const state = wrapper.get('[data-source-state]');
    expect(state.text()).toBe('Website · Idle');
    expect(state.classes()).toEqual(expect.arrayContaining(['truncate', 'text-muted-foreground']));
    expect(state.classes().filter((name) => name.includes('hidden'))).toEqual([]);

    const attention = mountHeader({ shown: { status: 'needsAttention' } }).wrapper.get('[data-source-state]');
    expect(attention.text()).toBe('Website · Needs attention');
    expect(attention.classes()).toContain('text-warning-soft-foreground');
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
    expect(count!.classes()).toEqual(expect.arrayContaining(['text-sm', 'font-semibold', 'tabular-nums']));
    expect(caption!.text()).toBe('last 7 days');
    expect(caption!.classes()).toEqual(expect.arrayContaining(['text-xs', 'text-muted-foreground']));
    expect(trend.text()).not.toMatch(/\bnew\b/);
    for (const element of [label, count!, caption!])
      expect(element.classes().filter((name) => name.includes('hidden'))).toEqual([]);
  });

  it('sizes the bars to the avatar and centres the label against them', () => {
    const { wrapper } = mountHeader({ shown: { newPostsDaily: [1, 2, 3, 4, 5, 6, 7] } });
    expect(wrapper.get('[data-source-avatar]').classes()).toContain('size-10');
    const trend = wrapper.get('[data-source-trend]');
    expect(trend.classes()).toEqual(expect.arrayContaining(['flex', 'items-center']));
    expect(trend.classes()).not.toContain('items-end');
    const days = trend.findAll('[data-day]');
    for (const day of days) expect(day.attributes('style')).toContain('height: 40px');
    expect(days[6]!.get('span').attributes('style')).toContain('height: 40px');
    expect(trend.get('[role="slider"]').classes()).toEqual(expect.arrayContaining(['items-end', 'relative']));
    const label = trend.get('[data-source-trend-label]');
    expect(label.classes()).toEqual(expect.arrayContaining(['flex', 'flex-col']));
    expect(label.classes()).not.toContain('h-7');
  });

  it('leaves the trend out without daily counts', () => {
    const { wrapper } = mountHeader({ shown: { newPostsDaily: [] } });
    expect(wrapper.find('[data-source-trend]').exists()).toBe(false);
  });
});

describe('source header controls', () => {
  it('ends the header in the two knob controls at every width: the reading switch and the run control', () => {
    const { wrapper } = mountHeader();
    const column = strip(wrapper);
    expect(column.element.parentElement).toBe(wrapper.get('header > div').element);
    expect(column.element.nextElementSibling).toBeNull();
    expect(column.classes().filter((name) => name.includes('hidden'))).toEqual([]);
    expect(column.find('a').exists()).toBe(false);

    const controls = column.findAll('button');
    expect(controls.map((control) => control.attributes('aria-label'))).toEqual(['Read Afisha.uz', 'Collect now']);
    for (const control of controls) {
      expect(control.classes()).toEqual(
        expect.arrayContaining(['h-[42px]', 'rounded-full', 'border', 'text-xs', 'font-semibold']),
      );
      expect(control.get('[data-knob]').attributes('aria-hidden')).toBe('true');
    }
    expect(controls[0]!.attributes()).toMatchObject({ role: 'switch', 'aria-checked': 'true' });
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
    const { wrapper } = mountHeader({ type: 'telegram', shown: { url: 'https://t.me/afisha_uz' } });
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

  it('pauses and resumes the source from the reading switch', async () => {
    const { wrapper, session } = mountHeader();
    const reading = () => strip(wrapper).get('[role="switch"]');
    const knobIcons = () =>
      strip(wrapper)
        .findAll('[data-knob] svg')
        .map((icon) => icon.classes().find((name) => name.endsWith('-icon') && name !== 'lucide-icon'));
    expect(knobIcons()).toEqual(['lucide-plug-icon', 'lucide-fast-forward-icon']);
    await reading().trigger('click');
    expect(session.setPostSourcePaused).toHaveBeenLastCalledWith('source-1', true, { quiet: true });

    await wrapper.setProps({ source: { ...source, postSourceStatus: 'paused' } as PostSourceOverviewModel });
    expect(reading().attributes('aria-checked')).toBe('false');
    expect(reading().classes()).toContain('text-muted-foreground');
    expect(knobIcons()).toEqual(['lucide-plug-icon', 'lucide-fast-forward-icon']);
    expect(
      strip(wrapper)
        .findAll('[data-knob]')
        .map((knob) => knob.attributes('data-knob-tone')),
    ).toEqual(['solid', 'off']);
    expect(wrapper.get('[data-source-state]').text()).toBe('Website · Disabled');
    await reading().trigger('click');
    expect(session.setPostSourcePaused).toHaveBeenLastCalledWith('source-1', false, { quiet: true });
    expect(session.setPostSourcePaused).toHaveBeenCalledTimes(2);
  });

  it('disables the reading switch with its reason on a host without source enablement', async () => {
    const { wrapper, session } = mountHeader({ shown: { postSourceStatus: undefined } });
    const reading = strip(wrapper).get('[role="switch"]');
    expect(reading.attributes('disabled')).toBeDefined();
    expect(reading.attributes('data-state')).toBe('disabled');
    expect(reading.element.parentElement!.getAttribute('aria-label')).toBe(
      'Source enablement is unavailable on this server version.',
    );
    expect(reading.element.parentElement!.getAttribute('tabindex')).toBe('0');
    await reading.trigger('click');
    expect(session.setPostSourcePaused).not.toHaveBeenCalled();
  });

  it('runs a collection from the run control', async () => {
    const { wrapper, session } = mountHeader({
      pipelines: [{ id: 'pipeline-1', postSourceId: 'source-1', status: 'active', schedules: [] }],
      shown: { sections: [{ isPaused: false, isCollecting: true }] } as unknown as Partial<PostSourceOverviewModel>,
    });
    const collect = strip(wrapper).get('button[aria-label="Collect now"]');
    expect(collect.attributes('disabled')).toBeUndefined();
    await collect.trigger('click');
    expect(session.collectNow).toHaveBeenCalledWith('source-1', { quiet: true });
  });

  it('draws the run control without an action for a source that cannot be collected by hand', () => {
    const { wrapper } = mountHeader({ type: 'instagram' });
    expect(
      strip(wrapper)
        .findAll('button')
        .map((control) => control.attributes('aria-label')),
    ).toEqual(['Read Afisha.uz']);
    const run = strip(wrapper).get('[data-source-run]');
    expect(run.element.tagName).toBe('DIV');
    expect(run.attributes('aria-label')).toBeUndefined();
    expect(wrapper.text()).not.toContain('Collect now');
    expect(wrapper.get('[data-source-home]').attributes('aria-label')).toBe('Open source');
  });

  it('draws both controls without an action to a viewer who cannot operate, keeping the avatar link', () => {
    const { wrapper } = mountHeader({ operator: false });
    expect(strip(wrapper).find('button').exists()).toBe(false);
    expect(strip(wrapper).get('[data-source-reading]').text()).toContain('on');
    expect(wrapper.get('[data-source-home]').attributes('aria-label')).toBe('Open the site');
  });

  it("trims each control's words to one line, the full words in their title", async () => {
    const { wrapper } = mountHeader({ operator: false });
    const words = () =>
      strip(wrapper)
        .findAll('[data-knob-words] .truncate')
        .map((span) => [span.attributes('title'), span.classes().includes('min-w-0')]);
    expect(words()).toEqual([
      ['on', true],
      ['run now', true],
    ]);
    await wrapper.setProps({ source: { ...source, postSourceStatus: 'paused' } as PostSourceOverviewModel });
    expect(words()).toEqual([
      ['off', true],
      ['off', true],
    ]);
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
