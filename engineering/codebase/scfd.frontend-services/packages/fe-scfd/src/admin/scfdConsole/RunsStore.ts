import { NoticeTone } from '@wod-sdk-beta/fe/feedback';
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import type { Result } from '@wod-sdk-beta/fe/foundation/results';
import { ContentSourceStatus, RunStatus, WorkType, type RunModel } from '../../contracts';
import type { ActionOptions, ActionStore } from './ActionStore';
import { isActiveRun } from './ConsoleFormat';
import { PipelinesTexts } from './texts/pipelines/PipelinesTexts';
import { RunsTexts } from './texts/runs/RunsTexts';
import type { ConsolePool } from './ConsolePool';
import type { ContentSourcesStore } from './ContentSourcesStore';
import { runProblem } from './RunWords';
import type { ScfdConsoleOptions } from './ScfdConsole';

/** A watched run the loaded runs lack this long is forgotten. @internal */
const WatchMissingMs = 10 * 60_000;

/** The workspace's runs: each pipeline's newest, starting and stopping them, and the watch on the started ones. */
export function createRunsStore(
  options: ScfdConsoleOptions,
  pool: ConsolePool,
  { failure, mutate, report, write }: ActionStore,
  { contentSourceOf, overviewOf, sourceName }: ContentSourcesStore,
) {
  const { runs } = pool;
  const { data: pipelines } = pool.pipelines;
  /** The runs `collectNow` started, by id, watched until they end: their source, and since when they are not loaded. */
  const watchedRuns = new Map<string, { contentSourceId: string; missingSince?: number }>();

  function runsOf(pipelineId: string) {
    return runs.value.filter((run) => run.pipelineId === pipelineId);
  }

  /** Reports each watched run that ended failed or interrupted once, and forgets the ended or missing ones. */
  function reportWatchedRuns() {
    if (!watchedRuns.size) return;
    const now = Date.now();
    const loadedRuns = new Map(runs.value.map((run) => [run.id, run]));
    for (const [id, watched] of watchedRuns) {
      const run = loadedRuns.get(id);
      if (!run) {
        watched.missingSince ??= now;
        if (now - watched.missingSince >= WatchMissingMs) watchedRuns.delete(id);
        continue;
      }
      watched.missingSince = undefined;
      if (isActiveRun(run)) continue;
      watchedRuns.delete(id);
      if (run.status !== RunStatus.Failed && run.status !== RunStatus.Interrupted) continue;
      const title = RunsTexts.actions.failed(sourceName(watched.contentSourceId));
      const problem = runProblem(run);
      const description = problem ? problem.sentence || problem.label : undefined;
      if (options.feedback)
        options.feedback.notify({ tone: NoticeTone.Danger, title, ...(description ? { description } : {}) });
      else failure.value = title;
    }
  }

  function startRun(pipelineId: string, kind: WorkType = WorkType.Capture) {
    return mutate((api, signal) => api.startRun(pipelineId, kind, signal), RunsTexts.actions.queued);
  }

  /** Queues the configured entry stage for each enabled section, including legacy capture. */
  function collectNow(contentSourceId: string, options?: ActionOptions) {
    const source = contentSourceOf(contentSourceId);
    if (source && source.status !== ContentSourceStatus.Active) return Promise.resolve(false);
    const sections = overviewOf(contentSourceId)
      ?.sections.filter((section) => !section.isPaused && (section.postFollowUpCaptureType || section.isCollecting))
      .map((item) => ({ id: item.pipelineId, kind: item.postFollowUpCaptureType ?? WorkType.Capture }));
    if (!sections?.length) return Promise.resolve(false);
    return mutate(
      async (api, signal) => {
        let last: Result<RunModel, ApiFailure> | undefined;
        for (const section of sections) {
          last = await api.startRun(section.id, section.kind, signal);
          if (!last.ok) return last;
          watchedRuns.set(last.value.id, { contentSourceId });
        }
        return last!;
      },
      RunsTexts.actions.sourceRunsQueued(sections.length),
      options,
    );
  }

  /** Cancels one run; resolves `true` once it stopped, and says why it did not. */
  async function stopRun(id: string) {
    const result = await write(
      (api, signal) => api.cancelRun(id, signal),
      (answer, isUnanswered) => {
        // No answer is no refusal: the run may have stopped.
        if (!answer.ok) report(answer.failure, isUnanswered ? undefined : PipelinesTexts.stop.failed);
      },
    );
    return result?.ok === true;
  }

  /** Cancels each active run of a source's sections as one action; resolves `true` once all stopped. */
  function stopContentSourceRuns(contentSourceId: string, options?: ActionOptions) {
    const ids = pipelines.value
      .filter((pipeline) => pipeline.contentSourceId === contentSourceId)
      .flatMap((pipeline) => runsOf(pipeline.id))
      .filter(isActiveRun)
      .map((run) => run.id);
    const last = overviewOf(contentSourceId)?.lastPostFollowUpCapture;
    if (last && isActiveRun(last) && !runs.value.some((run) => run.id === last.runId)) ids.push(last.runId);
    if (!ids.length) return Promise.resolve(false);
    return mutate(
      async (api, signal) => {
        let result: Result<RunModel, ApiFailure> | undefined;
        for (const id of ids) {
          result = await api.cancelRun(id, signal);
          if (!result.ok) return result;
        }
        return result!;
      },
      RunsTexts.actions.stopped,
      options,
    );
  }

  return {
    runsOf,
    startRun,
    collectNow,
    stopRun,
    stopContentSourceRuns,
    reportWatchedRuns,
    reset() {
      watchedRuns.clear();
    },
  };
}
