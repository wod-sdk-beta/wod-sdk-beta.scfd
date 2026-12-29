import { computed, onScopeDispose, readonly, ref, toValue, watch, type MaybeRefOrGetter } from 'vue';
import { useEventListener } from '@wod-sdk-beta/fe/foundation/dom';
import { ApiFailureFactory } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions } from '@wod-sdk-beta/fe/foundation/results';
import type { RunModel } from '../../contracts/EngineModels';
import type { PipelineStageKind, RunAttemptModel, RunStepModel } from '../../contracts/PipelineStagesModel';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import { createBundledRead } from './BundledRead';
import { isActiveRun } from './ConsoleFormat';
import { createLatestRead, createReadSlot, isReadKnown, timed } from './ConsoleRead';
import { ReadState } from './ReadState';
import { attemptKey, WholeRun } from './RunAttempts';
import { useScfdConsole } from './ScfdConsole';
import { useLanguageRead } from './UseLanguageRead';
import { PipelinePollMs } from './UsePipelineStages';

/** How often a run on a canvas is read at most, and polled without a run feed (ms). @internal */
const CanvasPollMs = 1000;

/** How often a run on a canvas is polled while a run feed names its changes (ms). @internal */
const FedCanvasPollMs = 5000;

/** The shortest time between two reads of what the steps of a run at work did (ms). @internal */
const TotalsPollMs = 2000;

/** The attempts one page of the audit holds. */
export const RunAuditLimit = 100;

/** Which run is read, and whose it must be. */
export interface RunAuditOptions {
  readonly contentSourceId: string;
  /** The run to read; nothing is asked without one. */
  readonly runId?: string | undefined;
  readonly pipelineId?: string | undefined;
  readonly stage?: PipelineStageKind | undefined;
  /** The run as the caller already knows it, shown until the first read lands. */
  readonly initialRun?: RunModel | undefined;
  /** Whether a canvas follows the run: it asks oftener and for the newest attempts first. */
  readonly isCanvas: boolean;
  /** Whether what each step did over the whole run is read too, and shown until the reader chooses an attempt. */
  readonly hasTotals?: boolean | undefined;
}

/** Reads one run with a page of its attempts, and follows it while it is active and the page is seen. */
export function useRunAudit(options: MaybeRefOrGetter<RunAuditOptions>) {
  const session = useScfdConsole();
  const asked = computed(() => toValue(options));
  const client = computed(() => session.client.value?.pipelineStages);
  const runSlot = createReadSlot<RunModel | undefined>(undefined);
  const attemptSlot = createReadSlot<readonly RunAttemptModel[]>([]);
  /** What each step did over the whole run; empty for a run that recorded no steps. */
  const totalSlot = createReadSlot<readonly RunStepModel[]>([]);
  const { data: attempts } = attemptSlot;
  const { data: totals } = totalSlot;
  /** When the run was last asked for (epoch milliseconds). */
  const askedAt = ref(0);
  /** When the totals are due again (epoch milliseconds); never once those of an ended run are in. */
  let totalsDueAt = 0;
  const failed = ref(false);
  /** Whether the attempts of the run asked for were read at least once. */
  const isRead = ref(false);
  /** The server forbids this caller the run, so no timer asks for it until somebody does or the tab is seen. */
  let isForbidden = false;
  const offset = ref(0);
  const firstChoice = () => (asked.value.hasTotals ? WholeRun : '');
  /** What the reader chose to see: the whole run, one attempt by its key, or the latest attempt when empty. */
  const selected = ref(firstChoice());

  function matches(candidate: RunModel) {
    const { runId, stage, pipelineId, contentSourceId } = asked.value;
    if (candidate.id !== runId || (stage && candidate.type !== stage)) return false;
    if (pipelineId) return candidate.pipelineId === pipelineId;
    // Without the pipelines nothing says whose run it is, and the server already checked that it may be read.
    const owner = session.pipelineOf(candidate.pipelineId);
    return owner ? owner.contentSourceId === contentSourceId : !isReadKnown(session.pipelineState.value);
  }

  const run = computed(() => {
    const value = runSlot.data.value ?? asked.value.initialRun;
    return value && matches(value) ? value : undefined;
  });
  const active = computed(() => !!run.value && isActiveRun(run.value));
  const attempt = computed(
    () =>
      attempts.value.find((row) => attemptKey(row) === selected.value) ??
      attempts.value.find((row) => !row.finishedAtUtc) ??
      attempts.value[0],
  );
  /** Whether the whole run is shown; a run of one attempt is that attempt, which says more. */
  const isWhole = computed(
    () => selected.value === WholeRun && totals.value.length > 0 && (attempts.value.length !== 1 || offset.value > 0),
  );

  watch(
    [
      () => asked.value.runId,
      () => asked.value.contentSourceId,
      () => asked.value.pipelineId,
      () => session.client.value,
    ],
    () => {
      offset.value = 0;
      selected.value = firstChoice();
      for (const slot of [runSlot, attemptSlot, totalSlot]) slot.reset();
      totalsDueAt = 0;
      isRead.value = false;
    },
    { flush: 'sync' },
  );

  const read = createLatestRead(async (signal) => {
    const api = client.value;
    const { runId, isCanvas, hasTotals } = asked.value;
    if (!api || !runId) return;
    askedAt.value = Date.now();
    const reading = timed(signal);
    const execution = await runSlot.land(signal, async () => {
      const answer = await api.run(runId, reading);
      return answer.ok && !matches(answer.value) ? ResultExtensions.fail(ApiFailureFactory.create('protocol')) : answer;
    });
    if (signal.aborted) return;
    isForbidden = !execution.ok && execution.failure.status === HttpStatus.Forbidden;
    if (!execution.ok) {
      failed.value = true;
      return;
    }
    // Read the attempts after the status so a terminal snapshot includes its last finished step.
    const isOver = !isActiveRun(execution.value!);
    const now = Date.now();
    const areTotalsDue = hasTotals && (isOver ? totalsDueAt < Infinity : now >= totalsDueAt);
    const [steps, sums] = await Promise.all([
      attemptSlot.land(signal, () => api.audit(runId, offset.value, RunAuditLimit, reading, isCanvas)),
      areTotalsDue ? totalSlot.land(signal, () => api.runSteps(runId, reading)) : undefined,
    ]);
    if (signal.aborted) return;
    const refusals = [steps, sums].flatMap((answer) => (answer && !answer.ok ? [answer.failure] : []));
    isForbidden = refusals.some((failure) => failure.status === HttpStatus.Forbidden);
    failed.value = refusals.length > 0;
    if (sums?.ok) totalsDueAt = isOver ? Infinity : now + TotalsPollMs;
    if (steps.ok) isRead.value = true;
  });

  /** Whether the run can be asked for: it is named, and so is its pipeline or the pipelines that say whose it is. */
  const isAskable = computed(() => {
    const { runId, pipelineId } = asked.value;
    return !!client.value && !!runId && (!!pipelineId || session.pipelineState.value !== ReadState.Loading);
  });

  watch(
    [
      client,
      () => asked.value.runId,
      () => asked.value.contentSourceId,
      () => asked.value.pipelineId,
      isAskable,
      offset,
      () => asked.value.isCanvas,
    ],
    (_now, _before, cancel) => {
      failed.value = false;
      if (!isAskable.value) return;
      attemptSlot.reset();
      void read.start();
      cancel(read.cancel);
    },
    { immediate: true },
  );
  /** Whether the run may still change, or its last read failed. */
  const isFollowed = computed(() => isAskable.value && (active.value || (!!run.value && failed.value)));
  const pollMs = computed(() => {
    if (!asked.value.isCanvas) return PipelinePollMs;
    return session.isRunFeedLive.value ? FedCanvasPollMs : CanvasPollMs;
  });

  function poll() {
    if (isFollowed.value && !isForbidden && !read.isReading && !document.hidden) void read.start();
  }

  // Each read starts the wait again, so a run just read for the feed is not read once more by the timer.
  watch(
    [isFollowed, pollMs, askedAt],
    (_now, _before, cancel) => {
      if (!isFollowed.value) return;
      const timer = window.setInterval(poll, pollMs.value);
      cancel(() => window.clearInterval(timer));
    },
    { immediate: true },
  );

  /** Reads a canvas's run for the changes the feed names together; a page out of sight reads once it is seen. */
  const changes = createBundledRead(async () => {
    if (isAskable.value && !document.hidden) await read.start();
  }, CanvasPollMs);
  const stopListening = session.onRunChanged((runId) => {
    if (asked.value.isCanvas && (runId ? runId === asked.value.runId : isFollowed.value)) changes.note();
  });
  onScopeDispose(() => {
    stopListening();
    changes.clear();
  });

  useEventListener('visibilitychange', () => {
    isForbidden = false;
    poll();
  });
  useLanguageRead(read.start);

  /** Turns to the next page of attempts, or the one before it. */
  function movePage(delta: number) {
    if (selected.value !== WholeRun) selected.value = '';
    offset.value += delta * RunAuditLimit;
  }

  return {
    client,
    run,
    active,
    attempts,
    /** The chosen attempt, else the one at work, else the first of the page. */
    attempt,
    totals,
    isWhole,
    selected,
    offset: readonly(offset),
    failed: readonly(failed),
    isRead: readonly(isRead),
    movePage,
    retry: () => read.start(),
  };
}
