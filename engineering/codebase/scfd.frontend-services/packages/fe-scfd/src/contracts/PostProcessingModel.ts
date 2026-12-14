import type { RunStatus } from './EngineModels';
/** A processor's result for one capture, separate from the source's asserted facts. */
export interface PostProcessingModel {
  readonly captureId: string;
  readonly contentSourceId: string;
  readonly linkId: string;
  readonly runId: string;
  readonly processor: string;
  readonly isCurrent: boolean;
  readonly processedAtUtc?: string | null;
  readonly runStatus: RunStatus;
  readonly isReviewRequired?: boolean;
  readonly output?: unknown;
}
