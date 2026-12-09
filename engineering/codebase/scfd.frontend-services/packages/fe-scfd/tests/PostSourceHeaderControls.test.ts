import { flushPromises, mount } from '@vue/test-utils';
import { Tooltip } from '@wow-two-beta/fe/presentation/overlays';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ref } from 'vue';
import SlashedPlugIcon from '../src/admin/scfdConsole/SlashedPlugIcon.vue';
import PostSourceHeader from '../src/admin/scfdConsole/PostSourceHeader.vue';
import { ScfdConsoleKey } from '../src/admin/scfdConsole/ScfdConsole';
import type { RunModel, PostSourceOverviewModel } from '../src/contracts';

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
  postSourceId: 'source-1',
  name: 'Afisha.uz',
  key: 'www_afisha_uz',
  type: 'web',
  url: 'https://www.afisha.uz/',
  readMethod: 'page',
  postPublisherId: 'group-1',
  status: 'healthy',
  postSourceStatus: 'active',
  permission: 'open',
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
} as unknown as PostSourceOverviewModel;

const pipelines = [{ id: 'pipeline-1', postSourceId: 'source-1', status: 'active', schedules: [] }];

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
/** The tooltip and accessible name of a reading switch held by a run-now collection. */
const StopRunNow = 'Stop the run-now collection before pausing this source';

/** One promise per call that the test settles: a start or stop the server has not answered yet. */
function deferred() {
  let settle!: (value: boolean) => void;
  const promise = new Promise<boolean>((resolve) => (settle = resolve));
  return { promise, settle };
}

function mountHeader({
  shown = {} as Partial<PostSourceOverviewModel>,
  operator = true,
  runs = [] as RunModel[],
  collectNow = vi.fn<(id: string, options?: { quiet?: boolean }) => Promise<boolean>>(async () => true),
  stopPostSourceRuns = vi.fn<(id: string, options?: { quiet?: boolean }) => Promise<boolean>>(async () => true),
  setPostSourcePaused = vi.fn<(id: string, paused: boolean, options?: { quiet?: boolean }) => Promise<boolean>>(
    async () => true,
  ),
} = {}) {
  const session = {
    pending: ref(false),
    canOperate: ref(operator),
    can: () => true,
    publisherOf: () => ({ id: 'group-1', name: 'Afisha' }),
    overviews: ref([]),
    pipelines: ref(pipelines),
    runs: ref(runs),
    capabilities: ref({}),
    client: ref(undefined),
    postSourceOf: () => undefined,
    setPostSourcePaused,
    collectNow,
    stopPostSourceRuns,
  };
  const wrapper = mount(PostSourceHeader, {
    props: { source: { ...source, ...shown } as PostSourceOverviewModel },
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
/**
 * The control's look: its state, which side the knob sits on, the track's and the knob's tones, and whether the knob
 * holds an icon.
 */
function look(control: ReturnType<typeof reading>) {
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
function tooltipOf(wrapper: ReturnType<typeof mount>, control: ReturnType<typeof reading>) {
  return wrapper
    .findAllComponents(Tooltip)
    .find((tooltip) => tooltip.findAll('[data-knob-side]').some((found) => found.element === control.element))
    ?.props('content');
}

describe('the reading switch', () => {
  it('stacks its tooltip one fact per line: the last success, the latest run when it did not succeed, then the action', () => {
    const lastPostFollowUpCapture = {
      ...source.lastPostFollowUpCapture!,
      runId: 'run-2',
      status: 'cancelled',
      reasonType: 'cancelled',
    } as const;
    const { wrapper } = mountHeader({ shown: { lastPostFollowUpCapture } as Partial<PostSourceOverviewModel> });
    const control = reading(wrapper);
    expect(tooltipOf(wrapper, control)).toMatch(
      /^Last successful collection\ntoday \d\d:\d\d · 4 new\nLatest run today \d\d:\d\d · cancelled\nPause source$/,
    );
    expect(control.get('[data-knob-words]').text()).toBe('last successful collection 3 h');
    expect(control.find('[data-knob-words] svg.lucide-folder-down-icon').exists()).toBe(true);
    const failed = mountHeader({
      shown: {
        lastPostFollowUpCapture: { ...lastPostFollowUpCapture, status: 'failed', reasonType: undefined },
      } as Partial<PostSourceOverviewModel>,
    });
    expect(failed.wrapper.get('[data-source-reading] [data-knob-words] svg').classes()).toContain(
      'lucide-folder-down-icon',
    );
    const never = mountHeader({
      shown: {
        lastPostFollowUpCapture,
        lastSuccessfulPostFollowUpCapture: undefined,
      } as Partial<PostSourceOverviewModel>,
    });
    expect(reading(never.wrapper).get('[data-knob-words]').text()).toBe('on');
    expect(tooltipOf(never.wrapper, reading(never.wrapper))).toMatch(
      /^no collection yet\nLatest run .+ · cancelled\nPause source$/,
    );
    const paused = mountHeader({ shown: { postSourceStatus: 'paused' } as Partial<PostSourceOverviewModel> });
    expect(tooltipOf(paused.wrapper, reading(paused.wrapper))).toBe('off\nResume source');
  });

  it('shows the slashed plug action at the end and the last run at the start when reading is on', () => {
    const { wrapper } = mountHeader();
    const control = reading(wrapper);
    expect(look(control)).toEqual({ state: 'on', side: 'end', track: 'on', knob: 'soft', icon: true });
    const plug = control.get('[data-knob] svg.lucide-plug-icon');
    expect(plug.attributes()).toMatchObject({ 'aria-hidden': 'true', fill: 'currentColor', width: '20' });
    expect(wrapper.findComponent(SlashedPlugIcon).exists()).toBe(true);
    expect(control.find('[data-knob] svg.lucide-pause-icon').exists()).toBe(false);
    expect(control.attributes()).toMatchObject({
      role: 'switch',
      'aria-checked': 'true',
      'aria-label': 'Read Afisha.uz',
    });
    expect(control.get('[data-knob-words]').classes()).toEqual(expect.arrayContaining(['ps-3.5', 'pe-[46px]']));
    expect(control.get('[data-knob-words]').text()).toBe('last successful collection 3 h');
    expect(control.get('[data-knob-words] svg').attributes('aria-hidden')).toBe('true');
    expect(control.attributes('aria-describedby')).toBe(control.get('[data-knob-words]').attributes('id'));
    expect(tooltipOf(wrapper, control)).toContain('Last successful collection');
  });

  it('shows the plain word "on", with no last-collection icon, before the first collection', () => {
    const { wrapper } = mountHeader({
      shown: { lastPostFollowUpCapture: undefined, lastSuccessfulPostFollowUpCapture: undefined },
    });
    const control = reading(wrapper);
    expect(control.get('[data-knob-words]').text()).toBe('on');
    expect(control.find('[data-knob-words] svg').exists()).toBe(false);
    expect(wrapper.text()).not.toContain('no collection yet');
  });

  it('tints the words red when the last run failed', () => {
    const failed = { ...source.lastPostFollowUpCapture!, status: 'failed' as const };
    const words = reading(mountHeader({ shown: { lastPostFollowUpCapture: failed } }).wrapper).get(
      '[data-knob-words] > span',
    );
    expect(words.classes()).toContain('text-destructive');
    expect(reading(mountHeader().wrapper).get('[data-knob-words] > span').classes()).not.toContain('text-destructive');
  });

  it('shows "off" beside the plain plug action when reading is paused', async () => {
    const { wrapper, session } = mountHeader({ shown: { postSourceStatus: 'paused' } });
    const control = reading(wrapper);
    expect(look(control)).toEqual({ state: 'off', side: 'start', track: 'off', knob: 'solid', icon: true });
    expect(control.attributes('disabled')).toBeUndefined();
    const plug = control.get('[data-knob] svg.lucide-plug-icon');
    expect(plug.attributes()).toMatchObject({
      'aria-hidden': 'true',
      fill: 'currentColor',
      width: '20',
    });
    expect(plug.classes()).toContain('rotate-45');
    expect(wrapper.findComponent(SlashedPlugIcon).exists()).toBe(false);
    expect(control.attributes('aria-checked')).toBe('false');
    expect(control.get('[data-knob-words]').text()).toBe('off');
    expect(control.get('[data-knob-words]').classes()).toEqual(expect.arrayContaining(['ps-[46px]', 'pe-3.5']));
    await control.trigger('click');
    expect(session.setPostSourcePaused).toHaveBeenCalledWith('source-1', false, { quiet: true });
  });

  it('stays where it was and turns red for 4 seconds, announced, when the change fails', async () => {
    vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] });
    vi.setSystemTime(new Date('2026-11-10T12:00:00Z'));
    const setPostSourcePaused = vi.fn(async () => false);
    const { wrapper } = mountHeader({ setPostSourcePaused });
    await reading(wrapper).trigger('click');
    await flushPromises();
    expect(setPostSourcePaused).toHaveBeenCalledWith('source-1', true, { quiet: true });
    const control = reading(wrapper);
    expect(look(control)).toEqual({ state: 'failed', side: 'end', track: 'danger', knob: 'danger', icon: true });
    expect(control.attributes('aria-checked')).toBe('true');
    expect(control.get('[data-knob-words]').text()).toBe("couldn't change");
    expect(wrapper.get('[data-source-strip] [aria-live="polite"]').text()).toBe("Couldn't change the source");

    vi.advanceTimersByTime(4000);
    await flushPromises();
    expect(look(reading(wrapper))).toEqual({ state: 'on', side: 'end', track: 'on', knob: 'soft', icon: true });
    expect(wrapper.get('[data-source-strip] [aria-live="polite"]').text()).toBe('');
  });

  it('shows the alert icon, not the plug, in its knob when the change fails', async () => {
    const { wrapper } = mountHeader({ setPostSourcePaused: vi.fn(async () => false) });
    await reading(wrapper).trigger('click');
    await flushPromises();
    const control = reading(wrapper);
    expect(look(control).state).toBe('failed');
    expect(control.get('[data-knob] svg.lucide-circle-alert-icon').attributes('aria-hidden')).toBe('true');
    expect(control.find('[data-knob] svg.lucide-plug-icon').exists()).toBe(false);
  });

  it('is disabled while the run control stops scheduled runs, then enabled again once they end', async () => {
    const stop = deferred();
    const stopPostSourceRuns = vi.fn(() => stop.promise);
    const runs = [run('run-2', 'running', 'pipeline-1', 'schedule')];
    const { wrapper, session } = mountHeader({ runs, stopPostSourceRuns });
    expect(look(reading(wrapper)).state).toBe('on');

    await runControl(wrapper).trigger('click');
    expect(stopPostSourceRuns).toHaveBeenCalledWith('source-1', { quiet: true });
    expect(look(runControl(wrapper)).state).toBe('stopping');
    const control = reading(wrapper);
    expect(look(control)).toMatchObject({ state: 'disabled', side: 'end' });
    expect(control.attributes('disabled')).toBeDefined();
    await control.trigger('click');
    expect(session.setPostSourcePaused).not.toHaveBeenCalled();

    stop.settle(true);
    session.runs.value = [run('run-2', 'cancelled', 'pipeline-1', 'schedule')];
    await flushPromises();
    expect(look(runControl(wrapper)).state).toBe('scheduled');
    expect(look(reading(wrapper))).toEqual({ state: 'on', side: 'end', track: 'on', knob: 'soft', icon: true });
    expect(reading(wrapper).attributes('disabled')).toBeUndefined();
  });

  it('is disabled while a run-now collection of the source is queued or running: stop it before pausing', async () => {
    for (const runs of [
      [run('run-2', 'running', 'pipeline-1', 'manual')],
      [run('run-2', 'queued', 'pipeline-1', 'manual')],
      [run('run-2', 'running', 'pipeline-1', 'schedule'), run('run-3', 'queued', 'pipeline-1', 'manual')],
    ]) {
      const { wrapper, session } = mountHeader({ runs });
      const control = reading(wrapper);
      expect(look(control)).toMatchObject({ state: 'disabled', side: 'end', icon: true });
      expect(wrapper.findComponent(SlashedPlugIcon).exists()).toBe(true);
      expect(look(control)).toMatchObject({ track: 'on', knob: 'off' });
      expect(control.attributes('disabled')).toBeDefined();
      expect(control.classes()).toEqual(expect.arrayContaining(['opacity-35', 'grayscale']));
      expect(control.element.parentElement!.getAttribute('aria-label')).toBe(StopRunNow);
      expect(tooltipOf(wrapper, control)).toBe(StopRunNow);
      await control.trigger('click');
      expect(session.setPostSourcePaused).not.toHaveBeenCalled();
    }
  });

  it('counts a run with no trigger, from a server that names none, as a run-now collection', () => {
    for (const shown of [
      {},
      { lastPostFollowUpCapture: { ...source.lastPostFollowUpCapture!, status: 'running' as const } },
    ]) {
      const runs = 'lastPostFollowUpCapture' in shown ? [] : [run('run-2', 'running')];
      const { wrapper } = mountHeader({ runs, shown });
      const control = reading(wrapper);
      expect(look(control).state).toBe('disabled');
      expect(tooltipOf(wrapper, control)).toBe(StopRunNow);
    }
  });

  it('stays enabled while only a scheduled run goes on: pausing is allowed and the run control keeps the run', async () => {
    const runs = [
      run('run-2', 'running', 'pipeline-1', 'schedule'),
      run('run-3', 'queued', 'pipeline-1', 'continuation'),
    ];
    const { wrapper, session } = mountHeader({ runs });
    const control = reading(wrapper);
    expect(look(control)).toEqual({ state: 'on', side: 'end', track: 'on', knob: 'soft', icon: true });
    expect(control.attributes('disabled')).toBeUndefined();
    expect(control.element.parentElement!.getAttribute('aria-label')).toBeNull();
    expect(tooltipOf(wrapper, control)).toMatch(/^Last successful collection\ntoday \d\d:\d\d · 4 new\nPause source$/);
    expect(look(runControl(wrapper))).toMatchObject({ state: 'running', side: 'end', knob: 'stop' });

    await control.trigger('click');
    expect(session.setPostSourcePaused).toHaveBeenCalledWith('source-1', true, { quiet: true });

    await wrapper.setProps({ source: { ...source, postSourceStatus: 'paused' } as PostSourceOverviewModel });
    expect(look(reading(wrapper))).toMatchObject({ state: 'off', side: 'start', knob: 'solid', icon: true });
    const stillRunning = runControl(wrapper);
    expect(look(stillRunning)).toEqual({ state: 'running', side: 'end', track: 'on', knob: 'stop', icon: true });
    expect(stillRunning.find('[data-knob] svg.lucide-square-icon').exists()).toBe(true);
    expect(stillRunning.get('[data-knob-words]').text()).toBe('running');
    expect(stillRunning.attributes('disabled')).toBeUndefined();
    await stillRunning.trigger('click');
    expect(session.stopPostSourceRuns).toHaveBeenCalledWith('source-1', { quiet: true });
  });

  it('reads the trigger of an active last collection the loaded runs do not hold', () => {
    const scheduled = {
      ...source.lastPostFollowUpCapture!,
      status: 'running' as const,
      triggerType: 'schedule' as const,
    };
    expect(look(reading(mountHeader({ shown: { lastPostFollowUpCapture: scheduled } }).wrapper)).state).toBe('on');
    const manual = { ...scheduled, triggerType: 'manual' as const };
    expect(look(reading(mountHeader({ shown: { lastPostFollowUpCapture: manual } }).wrapper)).state).toBe('disabled');
  });

  it('is drawn without an action to a viewer who cannot change the source', async () => {
    const { wrapper, session } = mountHeader({ operator: false });
    const control = reading(wrapper);
    expect(control.element.tagName).toBe('DIV');
    expect(control.attributes()).toMatchObject({ role: 'switch', 'aria-checked': 'true', 'aria-readonly': 'true' });
    expect(control.attributes('disabled')).toBeUndefined();
    expect(control.attributes('type')).toBeUndefined();
    expect(look(control)).toMatchObject({ state: 'on', side: 'end' });
    expect(control.text()).toBe('last successful collection 3 h');
    await control.trigger('click');
    expect(session.setPostSourcePaused).not.toHaveBeenCalled();
  });

  it('shows an off knob, not a solid one, on a paused source a viewer cannot change', () => {
    const { wrapper } = mountHeader({ operator: false, shown: { postSourceStatus: 'paused' } });
    expect(look(reading(wrapper))).toEqual({ state: 'off', side: 'start', track: 'off', knob: 'off', icon: true });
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
    expect(control.get('[data-knob] svg.lucide-fast-forward-icon').attributes()).toMatchObject({
      'aria-hidden': 'true',
      fill: 'currentColor',
      width: '16',
    });
    expect(control.find('[data-knob] svg.lucide-play-icon').exists()).toBe(false);
    expect(control.attributes('aria-label')).toBe('Collect now');
    expect(control.get('[data-knob-words]').text()).toBe('next scheduled run 2 h');
    expect(control.get('[data-knob-words]').classes()).toEqual(expect.arrayContaining(['ps-[46px]', 'pe-3.5']));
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

  it('keeps a scheduled run muted by a clock, with the reading age untinted', () => {
    const { wrapper } = mountHeader();
    const control = runControl(wrapper);
    expect(control.classes()).toContain('text-muted-foreground');
    const words = control.get('[data-timing]');
    expect(words.attributes('data-timing')).toBe('scheduled');
    expect(words.classes()).not.toContain('text-info');
    expect(words.classes()).not.toContain('text-warning');
    const icon = control.get('[data-knob-words] svg');
    expect(icon.classes()).toContain('lucide-clock-icon');
    expect(icon.classes()).not.toContain('text-warning');
    expect(reading(wrapper).get('[data-knob-words] > span').classes()).not.toContain('text-warning');
  });

  it('shows a due run in info by an hourglass, the knob and track unchanged', () => {
    const { wrapper } = mountHeader({ shown: { nextPostFollowUpCaptureAt: '2026-11-10T11:56:00Z' } });
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'due', side: 'start', track: 'off', knob: 'solid', icon: true });
    const words = control.get('[data-timing]');
    expect(words.attributes('data-timing')).toBe('due');
    expect(words.classes()).toContain('text-info');
    const icon = control.get('[data-knob-words] svg');
    expect(icon.classes()).toEqual(expect.arrayContaining(['lucide-hourglass-icon', 'text-info']));
    expect(reading(wrapper).get('[data-knob-words] > span').classes()).not.toContain('text-warning');
  });

  it('shows a run 15 minutes late or more in warning by an alert clock, and turns the reading age warning too', () => {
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
    const words = control.get('[data-timing]');
    expect(words.attributes('data-timing')).toBe('late');
    expect(words.classes()).toContain('text-warning');
    const icon = control.get('[data-knob-words] svg');
    expect(icon.classes()).toEqual(expect.arrayContaining(['lucide-clock-alert-icon', 'text-warning']));
    expect(control.find('[data-knob-words] svg.lucide-clock-icon').exists()).toBe(false);
    const age = reading(wrapper).get('[data-knob-words] > span');
    expect(age.text()).toBe('last successful collection 6 days');
    expect(age.classes()).toContain('text-warning');
    expect(age.classes()).not.toContain('text-destructive');

    const failed = mountHeader({
      shown: {
        nextPostFollowUpCaptureAt: '2026-11-04T12:00:00Z',
        lastPostFollowUpCapture: { ...lastSuccessfulPostFollowUpCapture, runId: 'run-2', status: 'failed' },
        lastSuccessfulPostFollowUpCapture,
      },
    });
    const failedAge = reading(failed.wrapper).get('[data-knob-words] > span');
    expect(failedAge.classes()).toContain('text-destructive');
    expect(failedAge.classes()).not.toContain('text-warning');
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
    const words = reading(wrapper).get('[data-knob-words] > span');
    expect(words.text().toLowerCase()).toContain('running');
    expect(words.classes()).not.toContain('text-warning');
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
    expect(collectNow).toHaveBeenCalledWith('source-1', { quiet: true });
    expect(look(runControl(wrapper))).toMatchObject({ state: 'starting', side: 'start' });
    expect(runControl(wrapper).attributes('aria-busy')).toBe('true');
    expect(runControl(wrapper).find('[data-knob-spinner]').exists()).toBe(true);
    expect(look(reading(wrapper)).state).toBe('disabled');
    await runControl(wrapper).trigger('click');
    expect(collectNow).toHaveBeenCalledTimes(1);

    session.runs.value = [run('run-2', 'queued')];
    start.settle(true);
    await flushPromises();
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'running', side: 'end', track: 'on', knob: 'stop', icon: true });
    expect(control.get('[data-knob] svg.lucide-square-icon').attributes('fill')).toBe('currentColor');
    expect(control.attributes('aria-busy')).toBeUndefined();
    expect(control.get('[data-knob-words]').text()).toBe('queued');
    expect(control.get('[data-knob-words]').classes()).toEqual(expect.arrayContaining(['ps-3.5', 'pe-[46px]']));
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

  it('stops every run of the source: the knob spins, then slides back once no run remains', async () => {
    const stop = deferred();
    const stopPostSourceRuns = vi.fn(() => stop.promise);
    const { wrapper, session } = mountHeader({ runs: [run('run-2', 'running')], stopPostSourceRuns });
    await runControl(wrapper).trigger('click');
    expect(stopPostSourceRuns).toHaveBeenCalledWith('source-1', { quiet: true });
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
    expect(look(reading(wrapper)).state).toBe('on');
  });

  it('turns the stop knob red for 4 seconds, announced, then shows the run again when the stop fails', async () => {
    vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] });
    vi.setSystemTime(new Date('2026-11-10T12:00:00Z'));
    const stopPostSourceRuns = vi.fn(async () => false);
    const { wrapper } = mountHeader({ runs: [run('run-2', 'running')], stopPostSourceRuns });
    await runControl(wrapper).trigger('click');
    await flushPromises();
    expect(stopPostSourceRuns).toHaveBeenCalledWith('source-1', { quiet: true });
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

  it('shows "off" by a dimmed knob that keeps its icon in both controls and disables collecting when paused', async () => {
    const { wrapper, session } = mountHeader({ shown: { postSourceStatus: 'paused' } });
    const control = runControl(wrapper);
    expect(look(control)).toEqual({ state: 'disabled', side: 'start', track: 'off', knob: 'off', icon: true });
    expect(control.get('[data-knob] svg.lucide-fast-forward-icon').attributes('aria-hidden')).toBe('true');
    expect(control.attributes('disabled')).toBeDefined();
    expect(control.classes()).toEqual(expect.arrayContaining(['opacity-35', 'grayscale']));
    expect(control.get('[data-knob-words]').text()).toBe('off');
    expect(control.findAll('svg')).toHaveLength(1);
    expect(reading(wrapper).get('[data-knob-words]').text()).toBe('off');
    expect(reading(wrapper).findAll('svg')).toHaveLength(1);
    expect(reading(wrapper).find('[data-knob] svg.lucide-plug-icon').exists()).toBe(true);
    const reason = 'Enable this source to run a collection. Section choices are preserved.';
    expect(control.element.parentElement!.getAttribute('aria-label')).toBe(reason);
    expect(tooltipOf(wrapper, control)).toBe(reason);
    await control.trigger('click');
    expect(session.collectNow).not.toHaveBeenCalled();
  });

  it('is dimmed with an off knob while the source is off, for a viewer who cannot run it too', () => {
    const { wrapper } = mountHeader({ operator: false, shown: { postSourceStatus: 'paused' } });
    const control = runControl(wrapper);
    expect(look(control)).toMatchObject({ track: 'off', knob: 'off' });
    expect(control.classes()).toEqual(expect.arrayContaining(['opacity-35', 'grayscale']));
    expect(tooltipOf(wrapper, control)).toBeTruthy();
  });

  it('is drawn without an action to a viewer who cannot run the source', async () => {
    const { wrapper, session } = mountHeader({ operator: false, runs: [run('run-2', 'running')] });
    const control = runControl(wrapper);
    expect(control.element.tagName).toBe('DIV');
    expect(control.attributes('aria-label')).toBeUndefined();
    expect(look(control)).toMatchObject({ state: 'running', side: 'end' });
    await control.trigger('click');
    expect(session.stopPostSourceRuns).not.toHaveBeenCalled();
    expect(wrapper.find('[data-source-strip] button').exists()).toBe(false);
  });
});
