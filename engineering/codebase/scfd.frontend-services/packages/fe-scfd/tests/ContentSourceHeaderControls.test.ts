import { flushPromises, mount } from '@vue/test-utils';
import { Tooltip } from '@wod-sdk-beta/fe/presentation/overlays';
import { Activity, Clock, ClockAlert, FastForward, Hourglass, Pause, SearchCheck, Square } from 'lucide-vue-next';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { nextTick, ref } from 'vue';
import { moveConsoleClock } from '../src/admin/scfdConsole/ConsoleClock';
import { ConsoleLanguage, showConsoleLanguage } from '../src/admin/scfdConsole/ConsoleLanguage';
import ContentSourceHeader from '../src/admin/scfdConsole/ContentSourceHeader.vue';
import ContentSourceHeaderReading from '../src/admin/scfdConsole/ContentSourceHeaderReading.vue';
import { type ActionOptions, ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';
import type { RunModel, ContentSourceOverviewModel } from '../src/contracts';

const wrappers: ReturnType<typeof mount>[] = [];
/** The fixture's runs are dated 2026-11-10, so the clock is pinned there. */
beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] });
  vi.setSystemTime(new Date('2026-11-10T12:00:00Z'));
});
afterEach(() => {
  for (const wrapper of wrappers.splice(0)) wrapper.unmount();
  vi.useRealTimers();
});

/** Afisha.uz with one collected section, last collected 3 hours ago, next due in 2 hours. */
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
  lastPostFollowUpCapture: {
    runId: 'run-1',
    pipelineId: 'pipeline-1',
    at: '2026-11-10T09:00:00Z',
    status: 'completed',
    newPosts: 4,
    found: 23,
  },
  lastSuccessfulPostFollowUpCapture: {
    runId: 'run-1',
    pipelineId: 'pipeline-1',
    at: '2026-11-10T09:00:00Z',
    status: 'completed',
    newPosts: 4,
    found: 23,
  },
  nextPostFollowUpCaptureAt: '2026-11-10T14:00:00Z',
  sections: [{ pipelineId: 'pipeline-1', name: 'Fashion', isCollecting: true, isPaused: false }],
  newPostsDaily: [],
} as unknown as ContentSourceOverviewModel;

const pipelines = [{ id: 'pipeline-1', contentSourceId: 'source-1', status: 'active', schedules: [] }];

/** A run of the source's section; with no `trigger` it reads as a server that names none, which counts as manual. */
function run(id: string, status: RunModel['status'], pipelineId = 'pipeline-1', trigger?: RunModel['triggerType']) {
  return {
    id,
    pipelineId,
    status,
    type: 'capture',
    queuedAtUtc: '2026-11-10T11:59:00Z',
    ...(trigger ? { triggerType: trigger } : {}),
  } as RunModel;
}
/** One promise per call that the test settles: a start or stop the server has not answered yet. */
function deferred() {
  let settle!: (value: boolean) => void;
  const promise = new Promise<boolean>((resolve) => (settle = resolve));
  return { promise, settle };
}

function mountHeader({
  shown = {} as Partial<ContentSourceOverviewModel>,
  shownPipelines = pipelines as unknown[],
  operator = true,
  runs = [] as RunModel[],
  collectNow = vi.fn<(id: string, options?: ActionOptions) => Promise<boolean>>(async () => true),
  stopContentSourceRuns = vi.fn<(id: string, options?: { quiet?: boolean }) => Promise<boolean>>(async () => true),
} = {}) {
  const session = {
    pending: ref(false),
    canOperate: ref(operator),
    can: () => true,
    publisherOf: () => ({ id: 'group-1', name: 'Afisha' }),
    overviews: ref([]),
    pipelines: ref(shownPipelines),
    runs: ref(runs),
    capabilities: ref({}),
    capabilityErrors: ref({}),
    openCapabilities: () => () => undefined,
    client: ref(undefined),
    contentSourceOf: () => undefined,
    collectNow,
    stopContentSourceRuns,
  };
  const wrapper = mount(ContentSourceHeader, {
    props: { source: { ...source, ...shown } as ContentSourceOverviewModel },
    global: { provide: { [ScfdConsoleKey as symbol]: session } },
  });
  wrappers.push(wrapper);
  return { wrapper, session };
}

function reading(wrapper: ReturnType<typeof mount>) {
  return wrapper.get('[data-source-reading]');
}
function runControl(wrapper: ReturnType<typeof mount>) {
  return wrapper.get('[data-source-run]');
}
/** The control's look: its state, the knob's side, the track's and knob's tones, and whether the knob holds an icon. */
function look(control: ReturnType<typeof runControl>) {
  const knob = control.get('[data-knob]');
  return {
    state: control.attributes('data-state'),
    side: control.attributes('data-knob-side'),
    track: control.attributes('data-track-tone'),
    knob: knob.attributes('data-knob-tone'),
    icon: knob.find('svg').exists(),
  };
}
/** The content of the tooltip that wraps the given control, not of the first tooltip on the page. */
function tooltipOf(wrapper: ReturnType<typeof mount>, control: ReturnType<typeof runControl>) {
  return wrapper
    .findAllComponents(Tooltip)
    .find((tooltip) =>
      tooltip.findAll('[data-knob-side], [data-source-reading]').some((found) => found.element === control.element),
    )
    ?.props('content');
}

describe('the last collection', () => {
  it('stacks its tooltip one fact per line: the last success, then the latest run when it did not succeed', () => {
    const lastPostFollowUpCapture = {
      ...source.lastPostFollowUpCapture!,
      runId: 'run-2',
      status: 'cancelled',
      reasonType: 'cancelled',
    } as const;
    const { wrapper } = mountHeader({ shown: { lastPostFollowUpCapture } as Partial<ContentSourceOverviewModel> });
    const words = reading(wrapper);
    expect(tooltipOf(wrapper, words)).toMatch(
      /^Last successful collection\ntoday \d\d:\d\d · 4 new\nLatest run today \d\d:\d\d · cancelled$/,
    );
    expect(words.text()).toBe('last successful collection 3 h');
    expect(wrapper.findComponent(SearchCheck).exists()).toBe(true);
  });

  it('is read-only text for an operator too: no switch, no button', () => {
    const words = reading(mountHeader().wrapper);
    expect(words.element.tagName).toBe('P');
    expect(words.attributes('role')).toBeUndefined();
    expect(words.find('button, [role="switch"]').exists()).toBe(false);
  });

  it('reads "no collection yet", with no last-collection icon, before the first collection', () => {
    const { wrapper } = mountHeader({
      shown: { lastPostFollowUpCapture: undefined, lastSuccessfulPostFollowUpCapture: undefined },
    });
    expect(reading(wrapper).text()).toBe('no collection yet');
    expect(reading(wrapper).find('svg').exists()).toBe(false);
  });

  it.each([
    ['queued', Clock],
    ['running', Activity],
    ['paused', Pause],
  ] as const)('shows a %s run by its own icon and word, never as the last success', (status, icon) => {
    const lastPostFollowUpCapture = { ...source.lastPostFollowUpCapture!, runId: 'run-2', status };
    const { wrapper } = mountHeader({ shown: { lastPostFollowUpCapture } });
    expect(reading(wrapper).text()).toBe(status);
    expect(wrapper.findComponent(ContentSourceHeaderReading).findComponent(icon).exists()).toBe(true);
    expect(wrapper.findComponent(SearchCheck).exists()).toBe(false);
  });

  it('marks the words as failed when the last run failed', () => {
    const failed = { ...source.lastPostFollowUpCapture!, status: 'failed' as const };
    const words = reading(mountHeader({ shown: { lastPostFollowUpCapture: failed } }).wrapper);
    expect(words.attributes('data-tone')).toBe('danger');
    expect(reading(mountHeader().wrapper).attributes('data-tone')).toBeUndefined();
  });

  it('keeps a running collection stoppable after its source stops answering', async () => {
    const runs = [run('run-2', 'running', 'pipeline-1', 'schedule')];
    const { wrapper, session } = mountHeader({ runs });
    await wrapper.setProps({ source: { ...source, contentSourceStatus: 'unavailable' } as ContentSourceOverviewModel });
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'running', side: 'end', track: 'on', knob: 'stop', icon: true });
    expect(control.get('[data-knob-words]').text()).toBe('running');
    await control.trigger('click');
    expect(session.stopContentSourceRuns).toHaveBeenCalledWith('source-1', expect.objectContaining({ quiet: true }));
  });
});

describe('a paused collection', () => {
  it('reads as paused and can be stopped, never as nothing to run', async () => {
    const { wrapper, session } = mountHeader({ runs: [run('run-2', 'paused')] });
    const control = runControl(wrapper);
    expect(look(control)).toMatchObject({ state: 'running', side: 'end', knob: 'stop' });
    expect(control.get('[data-knob-words]').text()).toBe('paused');
    await control.trigger('click');
    expect(session.stopContentSourceRuns).toHaveBeenCalledWith('source-1', expect.objectContaining({ quiet: true }));
    expect(session.collectNow).not.toHaveBeenCalled();
  });

  it('says it waits for the provider, even when only the overview knows of the run', () => {
    const paused = { ...source.lastPostFollowUpCapture!, runId: 'run-2', status: 'paused' as const };
    const { wrapper } = mountHeader({ shown: { lastPostFollowUpCapture: paused } });
    expect(reading(wrapper).text()).toContain('paused');
    expect(tooltipOf(wrapper, reading(wrapper))).toContain('It resumes when the provider allows more reads');
    expect(look(runControl(wrapper))).toMatchObject({ state: 'running', knob: 'stop' });
  });
});

describe('the run control', () => {
  it('shows fast-forward at the start and the next run on the end side while scheduled', () => {
    const { wrapper } = mountHeader();
    const control = runControl(wrapper);
    expect(look(control)).toEqual({
      state: 'scheduled',
      side: 'start',
      track: 'off',
      knob: 'solid',
      icon: true,
    });
    expect(wrapper.findComponent(FastForward).exists()).toBe(true);
    expect(control.get('[data-knob] svg').attributes('aria-hidden')).toBe('true');
    expect(control.attributes('aria-label')).toBe('Collect now');
    expect(control.get('[data-knob-words]').text()).toBe('next scheduled run 2 h');
    expect(tooltipOf(wrapper, control)).toMatch(
      /^Next collection\ntoday \d\d:\d\d\nRun the configured collection now$/,
    );
  });

  it('keeps the plain track and the solid knob once the next run is due, its words saying how late', () => {
    const { wrapper } = mountHeader({ shown: { nextPostFollowUpCaptureAt: '2026-11-10T11:56:00Z' } });
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'due', side: 'start', track: 'off', knob: 'solid', icon: true });
    expect(control.find('[data-knob-words] svg').exists()).toBe(true);
    expect(control.get('[data-knob-words]').text()).toBe('next scheduled run due · 4 min late');
  });

  it('keeps a scheduled run quiet by a clock, with the reading age untinted', () => {
    const { wrapper } = mountHeader();
    const control = runControl(wrapper);
    expect(control.attributes('data-track-tone')).toBe('off');
    expect(control.get('[data-timing]').attributes('data-timing')).toBe('scheduled');
    expect(wrapper.findComponent(Clock).exists()).toBe(true);
    expect(reading(wrapper).attributes('data-tone')).toBeUndefined();
  });

  it('shows a due run by an hourglass, the knob and track unchanged', () => {
    const { wrapper } = mountHeader({ shown: { nextPostFollowUpCaptureAt: '2026-11-10T11:56:00Z' } });
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'due', side: 'start', track: 'off', knob: 'solid', icon: true });
    expect(control.get('[data-timing]').attributes('data-timing')).toBe('due');
    expect(wrapper.findComponent(Hourglass).exists()).toBe(true);
    expect(reading(wrapper).attributes('data-tone')).toBeUndefined();
  });

  it('shows a run 15 minutes late or more by an alert clock, and turns the reading age warning too', () => {
    const lastSuccessfulPostFollowUpCapture = {
      ...source.lastSuccessfulPostFollowUpCapture!,
      at: '2026-11-04T09:00:00Z',
    };
    const { wrapper } = mountHeader({
      shown: {
        nextPostFollowUpCaptureAt: '2026-11-04T12:00:00Z',
        lastPostFollowUpCapture: lastSuccessfulPostFollowUpCapture,
        lastSuccessfulPostFollowUpCapture,
      },
    });
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'due', side: 'start', track: 'off', knob: 'solid', icon: true });
    expect(control.get('[data-knob-words]').text()).toBe('next scheduled run due · 6 d late');
    expect(control.get('[data-timing]').attributes('data-timing')).toBe('late');
    expect(wrapper.findComponent(ClockAlert).exists()).toBe(true);
    expect(wrapper.findComponent(Clock).exists()).toBe(false);
    const age = reading(wrapper);
    expect(age.text()).toBe('last successful collection 6 days');
    expect(age.attributes('data-tone')).toBe('warning');

    const failed = mountHeader({
      shown: {
        nextPostFollowUpCaptureAt: '2026-11-04T12:00:00Z',
        lastPostFollowUpCapture: { ...lastSuccessfulPostFollowUpCapture, runId: 'run-2', status: 'failed' },
        lastSuccessfulPostFollowUpCapture,
      },
    });
    expect(reading(failed.wrapper).attributes('data-tone')).toBe('danger');
  });

  it('keeps the reading words of a live last run untinted while the next run is late, though the loaded run has ended', () => {
    const lastSuccessfulPostFollowUpCapture = {
      ...source.lastSuccessfulPostFollowUpCapture!,
      at: '2026-11-04T09:00:00Z',
    };
    const { wrapper } = mountHeader({
      runs: [run('run-2', 'completed', 'pipeline-1', 'schedule')],
      shown: {
        nextPostFollowUpCaptureAt: '2026-11-04T12:00:00Z',
        lastPostFollowUpCapture: {
          ...lastSuccessfulPostFollowUpCapture,
          runId: 'run-2',
          at: '2026-11-10T11:59:00Z',
          status: 'running',
        },
        lastSuccessfulPostFollowUpCapture,
      },
    });
    const words = reading(wrapper);
    expect(words.text().toLowerCase()).toContain('running');
    expect(words.attributes('data-tone')).toBeUndefined();
  });

  it('reads "run now", with no clock, while nothing is scheduled', () => {
    const { wrapper } = mountHeader({ shown: { nextPostFollowUpCaptureAt: undefined } });
    const control = runControl(wrapper);
    expect(control.attributes('data-state')).toBe('scheduled');
    expect(control.get('[data-knob-words]').text()).toBe('run now');
    expect(control.find('[data-knob-words] svg').exists()).toBe(false);
    expect(wrapper.text()).not.toContain('not scheduled');
    expect(tooltipOf(wrapper, control)).toContain('No runs scheduled');
  });

  it('spins the knob while the collection starts, then moves it to the end once the run shows', async () => {
    const start = deferred();
    const collectNow = vi.fn(() => start.promise);
    const { wrapper, session } = mountHeader({ collectNow });
    await runControl(wrapper).trigger('click');
    expect(collectNow).toHaveBeenCalledWith('source-1', expect.objectContaining({ quiet: true }));
    expect(look(runControl(wrapper))).toMatchObject({ state: 'starting', side: 'start' });
    expect(runControl(wrapper).attributes('aria-busy')).toBe('true');
    expect(runControl(wrapper).find('[data-knob-spinner]').exists()).toBe(true);
    await runControl(wrapper).trigger('click');
    expect(collectNow).toHaveBeenCalledTimes(1);

    session.runs.value = [run('run-2', 'queued')];
    start.settle(true);
    await flushPromises();
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'running', side: 'end', track: 'on', knob: 'stop', icon: true });
    expect(wrapper.findComponent(Square).exists()).toBe(true);
    expect(control.attributes('aria-busy')).toBeUndefined();
    expect(control.get('[data-knob-words]').text()).toBe('queued');
    expect(control.attributes('aria-label')).toBe('Stop the collection');
  });

  it('turns red and says so when the start fails, and tries again on the next press', async () => {
    const collectNow = vi.fn(async () => false);
    const { wrapper } = mountHeader({ collectNow });
    await runControl(wrapper).trigger('click');
    await flushPromises();
    const control = runControl(wrapper);
    expect(look(control)).toEqual({
      state: 'failed',
      side: 'start',
      track: 'danger',
      knob: 'danger',
      icon: true,
    });
    expect(control.get('[data-knob-words]').text()).toBe("couldn't start");
    expect(wrapper.get('[data-source-strip] [aria-live="polite"]').text()).toBe("Couldn't start the collection");
    await control.trigger('click');
    await flushPromises();
    expect(collectNow).toHaveBeenCalledTimes(2);
  });

  it.each([
    ['start', [] as unknown[]],
    ['stop', [run('run-2', 'running')]],
  ])('claims no failure for a %s that got no answer, which may have landed', async (action, runs) => {
    const unanswered = vi.fn(async (_id: string, options?: ActionOptions) => {
      options?.onUnanswered?.();
      return false;
    });
    const { wrapper } = mountHeader(
      action === 'start'
        ? { collectNow: unanswered }
        : { runs: runs as ReturnType<typeof run>[], stopContentSourceRuns: unanswered },
    );
    await runControl(wrapper).trigger('click');
    await flushPromises();
    expect(unanswered).toHaveBeenCalledOnce();
    expect(look(runControl(wrapper)).state).not.toBe('failed');
    expect(wrapper.get('[data-source-strip] [aria-live="polite"]').text()).toBe('');
  });

  it('shows the message the server refused the start with, not a general failure', async () => {
    const refusal = 'This host has not loaded the package of the source.';
    const collectNow = vi.fn(async (_id: string, options?: { onFailure?: (reason: string) => void }) => {
      options?.onFailure?.(refusal);
      return false;
    });
    const { wrapper } = mountHeader({ collectNow });
    await runControl(wrapper).trigger('click');
    await flushPromises();
    expect(look(runControl(wrapper)).state).toBe('failed');
    expect(tooltipOf(wrapper, runControl(wrapper))).toBe(`${refusal}\nPress to try again.`);
    expect(wrapper.get('[data-source-strip] [aria-live="polite"]').text()).toBe(
      `Couldn't start the collection. ${refusal}`,
    );
  });

  it('reads an unavailable source as not available, with the reason and no run action', () => {
    const reason = 'This host has not loaded the package that reads this source. Collected posts stay readable.';
    // The section's stored stage schedule keeps its due time, as the pipelines read gives it.
    const schedule = {
      type: 'postPreviewCapture',
      modeType: 'interval',
      isEnabled: true,
      nextDueAtUtc: '2026-11-10T14:00:00Z',
    };
    const { wrapper } = mountHeader({
      shown: {
        isAvailable: false,
        sections: [{ pipelineId: 'pipeline-1', name: 'Fashion', isCollecting: false, isPaused: false }],
        nextPostFollowUpCaptureAt: undefined,
      } as unknown as Partial<ContentSourceOverviewModel>,
      shownPipelines: [{ ...pipelines[0], schedules: [schedule] }],
    });
    expect(wrapper.get('[data-source-state]').text()).toBe('Website · Not available');
    const why = wrapper.findAllComponents(Tooltip).find((tooltip) => tooltip.find('[data-source-state]').exists());
    expect(why?.props('content')).toBe(reason);
    expect(runControl(wrapper).attributes('data-state')).toBe('disabled');
    expect(tooltipOf(wrapper, runControl(wrapper))).toBe(reason);
    expect(wrapper.find('[data-timing]').exists()).toBe(false);
    expect(wrapper.find('button[aria-label="Collect now"]').attributes('disabled')).toBeDefined();
  });

  it('runs with a stop square at the end and "queued" while every run waits', () => {
    const running = runControl(mountHeader({ runs: [run('a', 'queued'), run('b', 'running')] }).wrapper);
    expect(look(running)).toEqual({ state: 'running', side: 'end', track: 'on', knob: 'stop', icon: true });
    expect(running.get('[data-knob-words]').text()).toBe('running');

    const other = runControl(mountHeader({ runs: [run('c', 'running', 'pipeline-9')] }).wrapper);
    expect(look(other).state).toBe('scheduled');

    const lastQueued = { ...source.lastPostFollowUpCapture!, status: 'queued' as const };
    const queued = runControl(mountHeader({ shown: { lastPostFollowUpCapture: lastQueued } }).wrapper);
    expect(look(queued)).toMatchObject({ state: 'running', side: 'end' });
    expect(queued.get('[data-knob-words]').text()).toBe('queued');

    const finished = runControl(
      mountHeader({
        shown: { lastPostFollowUpCapture: { ...lastQueued, status: 'running' } },
        runs: [run('run-1', 'completed')],
      }).wrapper,
    );
    expect(look(finished).state).toBe('scheduled');
  });

  it('says how long the run at work has lasted, from its first full minute, and moves with the clock', async () => {
    const startedAt = (time: string) => ({ ...run('a', 'running'), startedAtUtc: `2026-11-10T${time}Z` });
    const words = (wrapper: ReturnType<typeof mount>) => runControl(wrapper).get('[data-knob-words]').text();
    const { wrapper } = mountHeader({ runs: [startedAt('11:59:01')] });
    expect(words(wrapper)).toBe('running');

    vi.setSystemTime(new Date('2026-11-10T12:03:00Z'));
    moveConsoleClock();
    await nextTick();
    expect(words(wrapper)).toBe('running · 3 min');
    expect(words(mountHeader({ runs: [startedAt('10:58:00')] }).wrapper)).toBe('running · 1 h 5 min');
  });

  it('moves the wait for the next run and the age of the last one with the same clock', async () => {
    const { wrapper } = mountHeader();
    const words = () => [reading(wrapper).text(), runControl(wrapper).get('[data-knob-words]').text()];
    expect(words()).toEqual(['last successful collection 3 h', 'next scheduled run 2 h']);
    vi.setSystemTime(new Date('2026-11-10T13:00:00Z'));
    moveConsoleClock();
    await nextTick();
    expect(words()).toEqual(['last successful collection 4 h', 'next scheduled run 1 h']);
  });

  it('counts no time for a run that waits, or whose start is not known', () => {
    const words = (runs: RunModel[]) => runControl(mountHeader({ runs }).wrapper).get('[data-knob-words]').text();
    const startedAtUtc = '2026-11-10T11:00:00Z';
    expect(words([run('a', 'queued')])).toBe('queued');
    expect(words([{ ...run('a', 'paused'), startedAtUtc }])).toBe('paused');
    expect(words([run('a', 'running')])).toBe('running');
  });

  it('keeps the status and the time in full in the title, where a longer language is cut short', async () => {
    const { wrapper } = mountHeader({ runs: [{ ...run('a', 'running'), startedAtUtc: '2026-11-10T11:57:00Z' }] });
    const shown = () => {
      const words = runControl(wrapper).get('[data-knob-words]');
      return [words.text(), words.get('[title]').attributes('title')].map((text) => text?.replace(/\u00a0/g, ' '));
    };
    try {
      await showConsoleLanguage(ConsoleLanguage.Russian);
      await nextTick();
      expect(shown()).toEqual(['выполняется · 3 мин', 'выполняется · 3 мин']);
      await showConsoleLanguage(ConsoleLanguage.Uzbek);
      await nextTick();
      expect(shown()).toEqual(['bajarilmoqda · 3 daq', 'bajarilmoqda · 3 daqiqa']);
    } finally {
      await showConsoleLanguage(ConsoleLanguage.English);
    }
  });

  it('stops every run of the source: the knob spins, then slides back once no run remains', async () => {
    const stop = deferred();
    const stopContentSourceRuns = vi.fn(() => stop.promise);
    const { wrapper, session } = mountHeader({ runs: [run('run-2', 'running')], stopContentSourceRuns });
    await runControl(wrapper).trigger('click');
    expect(stopContentSourceRuns).toHaveBeenCalledWith('source-1', expect.objectContaining({ quiet: true }));
    expect(look(runControl(wrapper))).toMatchObject({ state: 'stopping', side: 'end', knob: 'stop' });
    expect(runControl(wrapper).find('[data-knob-spinner]').exists()).toBe(true);
    expect(runControl(wrapper).attributes('aria-label')).toBe('Stop the collection');

    stop.settle(true);
    await flushPromises();
    expect(look(runControl(wrapper)).state).toBe('stopping');
    session.runs.value = [run('run-2', 'cancelled')];
    await flushPromises();
    expect(look(runControl(wrapper))).toMatchObject({ state: 'scheduled', side: 'start', icon: true });
    expect(runControl(wrapper).get('[data-knob-words]').text()).toBe('next scheduled run 2 h');
  });

  it('turns the stop knob red for 4 seconds, announced, then shows the run again when the stop fails', async () => {
    vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] });
    vi.setSystemTime(new Date('2026-11-10T12:00:00Z'));
    const stopContentSourceRuns = vi.fn(async () => false);
    const { wrapper } = mountHeader({ runs: [run('run-2', 'running')], stopContentSourceRuns });
    await runControl(wrapper).trigger('click');
    await flushPromises();
    expect(stopContentSourceRuns).toHaveBeenCalledWith('source-1', expect.objectContaining({ quiet: true }));
    expect(look(runControl(wrapper))).toEqual({
      state: 'failed',
      side: 'end',
      track: 'danger',
      knob: 'danger',
      icon: true,
    });
    expect(runControl(wrapper).get('[data-knob-words]').text()).toBe("couldn't stop");
    expect(runControl(wrapper).attributes('aria-label')).toBe('Stop the collection');
    expect(wrapper.get('[data-source-strip] [aria-live="polite"]').text()).toBe("Couldn't stop the collection");

    vi.advanceTimersByTime(4000);
    await flushPromises();
    expect(look(runControl(wrapper))).toMatchObject({ state: 'running', side: 'end', knob: 'stop' });
    expect(wrapper.get('[data-source-strip] [aria-live="polite"]').text()).toBe('');
  });

  it('dims the run knob, with its icon, and says why when the source does not answer', async () => {
    const { wrapper, session } = mountHeader({ shown: { contentSourceStatus: 'unavailable' } });
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'disabled', side: 'start', track: 'off', knob: 'off', icon: true });
    expect(wrapper.findComponent(FastForward).exists()).toBe(true);
    expect(control.attributes('disabled')).toBeDefined();
    expect(control.attributes('data-disabled')).toBe('');
    expect(reading(wrapper).text()).toBe('last successful collection 3 h');
    const reason = 'This source is currently unavailable for collecting.';
    expect(control.element.parentElement!.getAttribute('aria-label')).toBe(reason);
    expect(tooltipOf(wrapper, control)).toBe(reason);
    await control.trigger('click');
    expect(session.collectNow).not.toHaveBeenCalled();
  });

  it('has an off knob while the source does not answer, for a viewer who cannot run it too', () => {
    const { wrapper } = mountHeader({ operator: false, shown: { contentSourceStatus: 'unavailable' } });
    const control = runControl(wrapper);
    expect(look(control)).toMatchObject({ track: 'off', knob: 'off' });
    expect(tooltipOf(wrapper, control)).toBeTruthy();
  });

  it('is drawn without an action to a viewer who cannot run the source', async () => {
    const { wrapper, session } = mountHeader({ operator: false, runs: [run('run-2', 'running')] });
    const control = runControl(wrapper);
    expect(control.element.tagName).toBe('DIV');
    expect(control.attributes('aria-label')).toBeUndefined();
    expect(look(control)).toMatchObject({ state: 'running', side: 'end' });
    await control.trigger('click');
    expect(session.stopContentSourceRuns).not.toHaveBeenCalled();
    expect(wrapper.find('[data-source-strip] button').exists()).toBe(false);
  });
});
