import { mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { computed, ref, shallowRef } from 'vue';
import type { RunModel } from '../src/contracts';
import type { RunAttemptModel, RunStepModel } from '../src/contracts/PipelineStagesModel';
import { WholeRun } from '../src/admin/scfdConsole/RunAttempts';
import type { RunListener } from '../src/admin/scfdConsole/ConsolePool';
import type { ScfdConsole } from '../src/admin/scfdConsole/ScfdConsole';
import { useRunAudit } from '../src/admin/scfdConsole/UseRunAudit';

let session: ScfdConsole;
vi.mock('../src/admin/scfdConsole/ScfdConsole', () => ({ useScfdConsole: () => session }));

const runOf = (id: string, status: RunModel['status']): RunModel => ({
  id,
  pipelineId: 'pipeline-1',
  type: 'postFollowUpCapture',
  triggerType: 'schedule',
  status,
  isAttentionNeeded: false,
  queuedAtUtc: '2026-12-29T08:00:00Z',
  captured: 0,
  unchanged: 0,
  discovered: 0,
  failed: 0,
  pages: 0,
  requests: 0,
  bytes: 0,
});

const attemptOf = (workItemId: string, isOver = true): RunAttemptModel => ({
  workItemId,
  step: 'detail',
  target: `https://source.example/${workItemId}`,
  attempt: 1,
  startedAtUtc: '2026-12-29T08:00:00Z',
  discovered: 0,
  operations: [],
  ...(isOver ? { finishedAtUtc: '2026-12-29T08:00:01Z' } : {}),
});

const totals: RunStepModel[] = [
  {
    key: 'fetch',
    completed: 2,
    failed: 0,
    skipped: 0,
    running: 0,
    interrupted: 0,
    elapsed: 'PT2S',
    startedAtUtc: '2026-12-29T08:00:00Z',
  },
];

/** What the server answers, changed by a test while the run is followed. */
const server = {
  status: 'running' as RunModel['status'],
  attempts: [] as RunAttemptModel[],
  totals: [] as RunStepModel[],
};
const calls = { run: vi.fn(), audit: vi.fn(), runSteps: vi.fn() };
let isHidden = false;
/** The run feed: whether it is connected, and who follows a run on it. */
const isRunFeedLive = ref(false);
const listeners = new Set<RunListener>();
const say = (runId?: string) => listeners.forEach((listener) => listener(runId));
let unmount = () => {};

beforeEach(() => {
  vi.useFakeTimers();
  vi.spyOn(document, 'hidden', 'get').mockImplementation(() => isHidden);
  Object.assign(server, { status: 'running', attempts: [attemptOf('b', false), attemptOf('a')], totals });
  calls.run.mockImplementation(async (id: string) => ({ ok: true, value: runOf(id, server.status) }));
  calls.audit.mockImplementation(async () => ({ ok: true, value: server.attempts }));
  calls.runSteps.mockImplementation(async () => ({ ok: true, value: server.totals }));
  session = {
    client: shallowRef({ pipelineStages: calls }),
    pipelineState: ref('ready'),
    pipelineOf: () => undefined,
    isRunFeedLive,
    onRunChanged(listener: RunListener) {
      listeners.add(listener);
      return () => listeners.delete(listener);
    },
  } as unknown as ScfdConsole;
});
afterEach(() => {
  unmount();
  isHidden = false;
  isRunFeedLive.value = false;
  vi.useRealTimers();
  vi.restoreAllMocks();
  for (const call of Object.values(calls)) call.mockReset();
});

/** Follows a run the way a canvas does, or a run's log. */
async function follow({ hasTotals = true, isCanvas = true } = {}) {
  const runId = ref('run-1');
  let audit!: ReturnType<typeof useRunAudit>;
  const options = computed(() => ({
    contentSourceId: 'source-1',
    pipelineId: 'pipeline-1',
    runId: runId.value,
    isCanvas,
    hasTotals,
  }));
  const wrapper = mount({
    setup() {
      audit = useRunAudit(options);
      return () => null;
    },
  });
  unmount = () => wrapper.unmount();
  await vi.advanceTimersByTimeAsync(0);
  return { audit, runId };
}

describe('the totals of a followed run', () => {
  it('are read with the audit, at most every two seconds', async () => {
    await follow();
    expect([calls.audit.mock.calls.length, calls.runSteps.mock.calls.length]).toEqual([1, 1]);
    await vi.advanceTimersByTimeAsync(1000);
    expect([calls.audit.mock.calls.length, calls.runSteps.mock.calls.length]).toEqual([2, 1]);
    await vi.advanceTimersByTimeAsync(5000);
    expect([calls.audit.mock.calls.length, calls.runSteps.mock.calls.length]).toEqual([7, 4]);
  });

  it('are read on after the device’s clock was set back', async () => {
    await follow();
    vi.setSystemTime(Date.now() - 2 * 3_600_000);
    await vi.advanceTimersByTimeAsync(5000);
    expect(calls.runSteps.mock.calls.length).toBeGreaterThan(1);
  });

  it('are read once more when the run has ended, and never after it', async () => {
    const { audit } = await follow();
    server.status = 'completed';
    server.totals = [{ ...totals[0]!, completed: 3 }];
    await vi.advanceTimersByTimeAsync(1000);
    expect(calls.runSteps).toHaveBeenCalledTimes(2);
    expect(audit.totals.value[0]?.completed).toBe(3);
    await vi.advanceTimersByTimeAsync(10_000);
    await audit.retry();
    expect(calls.runSteps).toHaveBeenCalledTimes(2);
  });

  it('are not read while the page is out of sight, nor by a page that shows none', async () => {
    await follow();
    isHidden = true;
    await vi.advanceTimersByTimeAsync(10_000);
    expect(calls.runSteps).toHaveBeenCalledTimes(1);
    unmount();
    isHidden = false;
    calls.runSteps.mockClear();
    await follow({ hasTotals: false });
    await vi.advanceTimersByTimeAsync(5000);
    expect(calls.runSteps).not.toHaveBeenCalled();
  });

  it('are read once for a finished run', async () => {
    server.status = 'completed';
    await follow();
    await vi.advanceTimersByTimeAsync(10_000);
    expect([calls.run, calls.audit, calls.runSteps].map((call) => call.mock.calls.length)).toEqual([1, 1, 1]);
  });

  it('are asked for again after a refusal, and the attempts stay on screen', async () => {
    calls.runSteps.mockImplementationOnce(async () => ({ ok: false, failure: { status: 503 } }));
    const { audit } = await follow();
    expect([audit.failed.value, audit.isWhole.value, audit.attempts.value.length]).toEqual([true, false, 2]);
    await vi.advanceTimersByTimeAsync(1000);
    expect([audit.failed.value, audit.isWhole.value]).toEqual([false, true]);
  });
});

describe('what is shown of a run', () => {
  it('is the whole run first, and an attempt once it is chosen', async () => {
    const { audit } = await follow();
    expect([audit.selected.value, audit.isWhole.value]).toEqual([WholeRun, true]);
    audit.selected.value = '';
    expect([audit.isWhole.value, audit.attempt.value?.workItemId]).toEqual([false, 'b']);
  });

  it('is the attempt of a run that has one, or of a run without totals', async () => {
    server.attempts = [attemptOf('a')];
    const one = await follow();
    expect([one.audit.isWhole.value, one.audit.attempt.value?.workItemId]).toEqual([false, 'a']);
    unmount();
    server.attempts = [attemptOf('b', false), attemptOf('a')];
    server.totals = [];
    const without = await follow();
    expect([without.audit.isWhole.value, without.audit.attempt.value?.workItemId]).toEqual([false, 'b']);
  });

  it('is the whole of another run again once that is followed, without the figures of the last', async () => {
    const { audit, runId } = await follow();
    audit.selected.value = '';
    runId.value = 'run-2';
    expect([audit.selected.value, audit.totals.value]).toEqual([WholeRun, []]);
    await vi.advanceTimersByTimeAsync(0);
    expect(calls.runSteps).toHaveBeenLastCalledWith('run-2', expect.anything());
    expect(audit.isWhole.value).toBe(true);
  });
});

describe('a canvas beside a live run feed', () => {
  const reads = () => calls.run.mock.calls.length;
  const see = (isSeen: boolean) => {
    isHidden = !isSeen;
    document.dispatchEvent(new Event('visibilitychange'));
  };

  it('reads its run when the feed names it, and polls only as a fallback', async () => {
    isRunFeedLive.value = true;
    const { audit } = await follow();
    await vi.advanceTimersByTimeAsync(3000);
    expect(reads()).toBe(1);

    server.status = 'completed';
    say('another run');
    await vi.advanceTimersByTimeAsync(900);
    expect(reads()).toBe(1);
    say('run-1');
    await vi.advanceTimersByTimeAsync(300);
    expect([reads(), audit.run.value?.status]).toEqual([2, 'completed']);
    await vi.advanceTimersByTimeAsync(60_000);
    expect(reads()).toBe(2);
  });

  it('draws a change the feed never told of within five seconds', async () => {
    isRunFeedLive.value = true;
    const { audit } = await follow();
    server.attempts = [attemptOf('b')];
    await vi.advanceTimersByTimeAsync(5000);
    expect([reads(), audit.attempts.value.length]).toEqual([2, 1]);
  });

  it('reads no oftener than it polls without the feed, however many changes the feed names', async () => {
    isRunFeedLive.value = true;
    await follow();
    for (let ms = 0; ms < 10_000; ms += 100) {
      say('run-1');
      await vi.advanceTimersByTimeAsync(100);
    }
    expect(reads()).toBeLessThanOrEqual(11);
  });

  it('polls every second again once the feed is lost, and reads once the feed is back', async () => {
    isRunFeedLive.value = true;
    await follow();
    isRunFeedLive.value = false;
    await vi.advanceTimersByTimeAsync(3000);
    expect(reads()).toBe(4);
    isRunFeedLive.value = true;
    say();
    await vi.advanceTimersByTimeAsync(300);
    expect(reads()).toBe(5);
  });

  it('asks nothing while the page is out of sight, and reads at once when it is seen again', async () => {
    isRunFeedLive.value = true;
    await follow();
    see(false);
    say('run-1');
    await vi.advanceTimersByTimeAsync(20_000);
    expect(reads()).toBe(1);
    see(true);
    await vi.advanceTimersByTimeAsync(0);
    expect(reads()).toBe(2);
  });

  it('keeps the attempts it shows when a read says the same, so nothing is drawn again', async () => {
    calls.audit.mockImplementation(async () => ({ ok: true, value: structuredClone(server.attempts) }));
    const { audit } = await follow();
    const shown = audit.attempts.value;
    await vi.advanceTimersByTimeAsync(1000);
    expect(calls.audit).toHaveBeenCalledTimes(2);
    expect(audit.attempts.value).toBe(shown);
  });
});

describe("a run's log beside a live run feed", () => {
  const reads = () => [calls.run.mock.calls.length, calls.audit.mock.calls.length, calls.runSteps.mock.calls.length];

  it('reads the run, its attempts and its totals when the feed names it, and polls only as a fallback', async () => {
    isRunFeedLive.value = true;
    const { audit } = await follow({ isCanvas: false });
    await vi.advanceTimersByTimeAsync(4500);
    expect(reads()).toEqual([1, 1, 1]);
    say('another run');
    server.status = 'completed';
    say('run-1');
    await vi.advanceTimersByTimeAsync(300);
    expect([reads(), audit.run.value?.status]).toEqual([[2, 2, 2], 'completed']);
    await vi.advanceTimersByTimeAsync(60_000);
    expect(reads()).toEqual([2, 2, 2]);
  });

  it('polls every four seconds without the feed, the attempts oldest first', async () => {
    await follow({ isCanvas: false });
    await vi.advanceTimersByTimeAsync(3900);
    expect(reads()).toEqual([1, 1, 1]);
    await vi.advanceTimersByTimeAsync(4100);
    expect(reads()).toEqual([3, 3, 3]);
    expect(calls.audit.mock.lastCall?.at(-1)).toBe(false);
  });
});
