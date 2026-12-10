import { type RunModel, RunReasonType, RunStatus } from '../../contracts';

/** Whether a run is still waiting or working. */
export function isActiveRun(run: RunModel) {
  return run.status === RunStatus.Queued || run.status === RunStatus.Running || run.status === RunStatus.Paused;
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
