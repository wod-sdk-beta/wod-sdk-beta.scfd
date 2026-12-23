import { type RunModel, RunReasonType, RunStatus } from '../../contracts';

/** The statuses of a run that has not ended, the one to show first in front: started work before a waiting run. */
const activeStatuses: readonly RunStatus[] = [RunStatus.Running, RunStatus.Paused, RunStatus.Queued];

/** Whether a run has not ended: it works, holds until its provider allows it again, or waits in the queue. */
export function isActiveRun(run: { readonly status: RunStatus }) {
  return activeStatuses.includes(run.status);
}

/** The run to show as current: one already started before a newer one waiting in the queue. */
export function activeRun<T extends { readonly status: RunStatus }>(runs: readonly T[]): T | undefined {
  return activeStatuses.map((status) => runs.find((run) => run.status === status)).find((run) => run !== undefined);
}

/** The partial endings that are a run's own budget running out, not something going wrong. */
const normalStops = new Set<RunReasonType>([RunReasonType.PageLimit, RunReasonType.ItemLimit]);

/** Whether a run needs an operator's eye: failed, interrupted, or partial for a reason other than its limits. */
export function isFailedRun(run: RunModel) {
  if (run.isAttentionNeeded !== undefined) return run.isAttentionNeeded;
  if (run.status === RunStatus.Partial)
    return run.completionReasonType === undefined || !normalStops.has(run.completionReasonType);
  return run.status === RunStatus.Failed || run.status === RunStatus.Interrupted;
}
