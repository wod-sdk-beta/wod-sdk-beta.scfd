import { type RunModel, RunStatus } from '../../contracts';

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

/** Whether a run needs an operator's eye, as the server judges it. */
export function isFailedRun(run: RunModel) {
  return run.isAttentionNeeded;
}
