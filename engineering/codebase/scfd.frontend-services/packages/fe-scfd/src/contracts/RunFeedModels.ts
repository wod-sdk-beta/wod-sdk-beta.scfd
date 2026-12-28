import type { RunStatus } from './EngineModels';

/** Mirrors `RunChangedMessage`: a run was written. It is a hint, so the run is read over REST. */
export interface RunChangedMessage {
  readonly runId: string;
  readonly pipelineId: string;
  readonly contentSourceId: string;
  /** The run's latest status. */
  readonly status: RunStatus;
}

/** Mirrors the SCFD hub: its path and the messages of `IScfdHubClient`. */
export const ScfdHubConstants = {
  path: '/hubs/scfd',
  runChanged: 'RunChanged',
  runsResync: 'RunsResync',
} as const;
