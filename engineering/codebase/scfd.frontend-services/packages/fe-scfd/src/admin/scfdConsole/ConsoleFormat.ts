import { type RunModel, RunReason, RunStatus } from '../../contracts';

/** Whether a run is still waiting or working. */
export function isActiveRun(run: RunModel) {
  return run.status === RunStatus.Queued || run.status === RunStatus.Running || run.status === RunStatus.Paused;
}

/** The partial endings that are a run's own budget running out, not something going wrong. */
const normalStops = new Set<RunReason>([RunReason.PageLimit, RunReason.ItemLimit]);

/**
 * Whether a run needs an operator's eye: it failed, was interrupted, or ended partial for a reason other than its page
 * or item limit. A run that stops at its limit is a normal stop (Afisha's 5-page collections end that way every time).
 */
export function isFailedRun(run: RunModel) {
  if (run.isAttentionNeeded !== undefined) return run.isAttentionNeeded;
  if (run.status === RunStatus.Partial)
    return run.completionReason === undefined || !normalStops.has(run.completionReason);
  return run.status === RunStatus.Failed || run.status === RunStatus.Interrupted;
}
